using Cronos;
using Fortissimo.Api.Common;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared.Zeitplaene;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Zeitplan;

/// <summary>
/// Liefert und ändert den wirksamen Stand der zeitgesteuerten Läufe: die Vorgabe aus dem Code, überschrieben
/// durch das, was die Verwaltung eingestellt hat.
/// </summary>
/// <param name="db">Der Datenbankkontext.</param>
/// <param name="registrierungen">Alle registrierten Läufe.</param>
/// <param name="signal">Weckt den Zeitplan-Dienst bei einer Änderung.</param>
/// <param name="laeufer">Führt Läufe aus.</param>
public sealed class ZeitplanService(
    FortissimoDbContext db, IEnumerable<ZeitplanRegistrierung> registrierungen, ZeitplanSignal signal, ZeitplanLaeufer laeufer)
{
    /// <summary>Liefert alle Läufe mit ihrem wirksamen Stand.</summary>
    /// <param name="jetztUtc">Der Zeitpunkt, von dem aus der nächste Lauf berechnet wird.</param>
    /// <returns>Eine Aufgabe, deren Ergebnis die Läufe in der Reihenfolge ihrer Bezeichnung enthält.</returns>
    public async Task<List<ZeitplanAufgabeDto>> Liste(DateTime jetztUtc)
    {
        var zeilen = await db.Zeitplaneinstellungen.AsNoTracking().ToDictionaryAsync(e => e.Schluessel);
        var optionen = (await db.Zeitplanoptionen.AsNoTracking().ToListAsync()).ToLookup(o => o.Lauf);
        return [.. registrierungen
            .Select(r => Dto(r, zeilen.GetValueOrDefault(r.Schluessel), [.. optionen[r.Schluessel]], jetztUtc))
            .OrderBy(d => d.Bezeichnung, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>Ändert Schalter, Takt und Einstellungen eines Laufs.</summary>
    /// <param name="schluessel">Die Kennung des Laufs.</param>
    /// <param name="dto">Die gewünschten Werte; Einstellungen, die fehlen, bleiben unverändert.</param>
    /// <param name="jetztUtc">Der Zeitpunkt, von dem aus der nächste Lauf berechnet wird.</param>
    /// <returns>Eine Aufgabe, deren Ergebnis den neuen Stand des Laufs enthält.</returns>
    /// <exception cref="HttpFehler">Der Lauf ist unbekannt (404) oder der Takt oder eine Einstellung ist ungültig (400).</exception>
    public async Task<ZeitplanAufgabeDto> Speichere(string schluessel, UpdateZeitplanDto dto, DateTime jetztUtc)
    {
        var registrierung = Finde(schluessel);
        if (TaktPruefung.Fehler(dto.Takt) is { } fehler) throw HttpFehler.Ungueltig(fehler);

        var gespeichert = await db.Zeitplanoptionen.Where(o => o.Lauf == schluessel).ToListAsync();
        if (dto.Optionen is { } gewuenscht) WendeOptionenAn(registrierung, gespeichert, gewuenscht);

        var zeile = await db.Zeitplaneinstellungen.SingleOrDefaultAsync(e => e.Schluessel == schluessel);
        if (zeile is null)
        {
            zeile = new Zeitplaneinstellung { Schluessel = schluessel };
            db.Zeitplaneinstellungen.Add(zeile);
        }

        // Nur Abweichungen von der Vorgabe werden gespeichert: Eine spaeter geaenderte Vorgabe im Code
        // wirkt so weiter, solange niemand ueberschrieben hat.
        zeile.Aktiv = dto.Aktiv == registrierung.StandardAktiv ? null : dto.Aktiv;
        var takt = dto.Takt.Normalisiert();
        var istStandard = takt == registrierung.StandardTakt.Normalisiert();
        zeile.Haeufigkeit = istStandard ? null : takt.Haeufigkeit;
        zeile.Uhrzeit = istStandard ? null : takt.Uhrzeit;
        zeile.Wochentage = istStandard ? null : takt.Wochentage;
        zeile.TagImMonat = istStandard ? null : takt.TagImMonat;
        zeile.IntervallStunden = istStandard ? null : takt.IntervallStunden;
        await db.SaveChangesAsync();

        signal.Melden();
        var aktuell = await db.Zeitplanoptionen.AsNoTracking().Where(o => o.Lauf == schluessel).ToListAsync();
        return Dto(registrierung, zeile, aktuell, jetztUtc);
    }

    /// <summary>Führt einen Lauf sofort aus, auch wenn er ausgeschaltet ist.</summary>
    /// <param name="schluessel">Die Kennung des Laufs.</param>
    /// <param name="ct">Ein Token zum Abbrechen.</param>
    /// <returns>Eine Aufgabe, deren Ergebnis das Ergebnis des Laufs enthält.</returns>
    /// <exception cref="HttpFehler">Der Lauf ist unbekannt (404) oder läuft gerade (409).</exception>
    public async Task<LaufErgebnisDto> FuehreAus(string schluessel, CancellationToken ct)
    {
        Finde(schluessel);
        var ergebnis = await laeufer.Laufen(schluessel, ct)
            ?? throw HttpFehler.Konflikt("Dieser Lauf wird gerade ausgeführt.");
        return new LaufErgebnisDto(ergebnis.Erfolg, ergebnis.Meldung);
    }

    /// <summary>Liefert den wirksamen Schalter und Takt eines Laufs.</summary>
    /// <param name="schluessel">Die Kennung des Laufs.</param>
    /// <returns>Eine Aufgabe, deren Ergebnis Schalter und Takt enthält.</returns>
    public async Task<(bool Aktiv, Takt Takt)> Wirksam(string schluessel)
    {
        var registrierung = Finde(schluessel);
        var zeile = await db.Zeitplaneinstellungen.AsNoTracking().SingleOrDefaultAsync(e => e.Schluessel == schluessel);
        return (zeile?.Aktiv ?? registrierung.StandardAktiv, WirksamerTakt(registrierung, zeile));
    }

    /// <summary>Prüft die gewünschten Werte gegen die Beschreibung des Laufs und trägt nur Abweichungen von der Vorgabe ein.</summary>
    /// <param name="registrierung">Die Beschreibung des Laufs.</param>
    /// <param name="gespeichert">Die gespeicherten Zeilen des Laufs; wird dem Ergebnis angepasst.</param>
    /// <param name="gewuenscht">Die gewünschten Werte.</param>
    private void WendeOptionenAn(ZeitplanRegistrierung registrierung, List<Zeitplanoption> gespeichert, IReadOnlyList<ZeitplanOptionWertDto> gewuenscht)
    {
        if (gewuenscht.GroupBy(o => o.Schluessel).FirstOrDefault(g => g.Count() > 1) is { } doppelt)
            throw HttpFehler.Ungueltig($"Die Einstellung „{doppelt.Key}“ steht doppelt in der Anfrage.");

        // Geprüft wird das Ergebnis: gespeicherte Werte, überlagert von den gewünschten. Sonst ließe sich eine
        // Grenze ändern, ohne dass der Vergleich mit der anderen, schon gespeicherten Grenze auffiele.
        // Zeilen zu Einstellungen, die der Lauf nicht mehr kennt (umbenannt oder entfernt), zählen nicht mit und
        // werden dabei aufgeräumt; sonst sperrten sie das Speichern für immer.
        foreach (var verwaist in gespeichert.Where(o => registrierung.Optionen.All(b => b.Schluessel != o.Option)).ToList())
        {
            db.Zeitplanoptionen.Remove(verwaist);
            gespeichert.Remove(verwaist);
        }

        var wirksam = gespeichert.ToDictionary(o => o.Option, o => o.Wert);
        foreach (var o in gewuenscht) wirksam[o.Schluessel] = o.Wert;
        if (LaufOptionPruefung.Fehler(registrierung.Optionen, wirksam) is { } fehler) throw HttpFehler.Ungueltig(fehler);

        foreach (var neu in gewuenscht)
        {
            var vorgabe = registrierung.Optionen.Single(o => o.Schluessel == neu.Schluessel).Vorgabe;
            var zeile = gespeichert.FirstOrDefault(o => o.Option == neu.Schluessel);
            if (neu.Wert == vorgabe)
            {
                if (zeile is not null) db.Zeitplanoptionen.Remove(zeile);
            }
            else if (zeile is null)
            {
                gespeichert.Add(db.Zeitplanoptionen.Add(new Zeitplanoption { Lauf = registrierung.Schluessel, Option = neu.Schluessel, Wert = neu.Wert }).Entity);
            }
            else
            {
                zeile.Wert = neu.Wert;
            }
        }
    }

    private ZeitplanRegistrierung Finde(string schluessel) =>
        registrierungen.FirstOrDefault(r => r.Schluessel == schluessel)
        ?? throw HttpFehler.NichtGefunden($"Der Lauf {schluessel} existiert nicht");

    private static Takt WirksamerTakt(ZeitplanRegistrierung registrierung, Zeitplaneinstellung? zeile) =>
        zeile?.Haeufigkeit is { } haeufigkeit
            ? new Takt(haeufigkeit, zeile.Uhrzeit ?? TimeOnly.MinValue, zeile.Wochentage ?? Wochentage.KEIN, zeile.TagImMonat ?? 1, zeile.IntervallStunden ?? 1)
            : registrierung.StandardTakt;

    /// <summary>Bildet eine Einstellung mit ihrem wirksamen Wert als Antwort ab.</summary>
    /// <param name="option">Die Einstellung.</param>
    /// <param name="zeilen">Die gespeicherten Zeilen des Laufs.</param>
    /// <returns>Die Einstellung mit Wert und der Angabe, ob sie der Vorgabe entspricht.</returns>
    private static ZeitplanOptionDto OptionDto(LaufOption option, IReadOnlyList<Zeitplanoption> zeilen)
    {
        var wert = zeilen.FirstOrDefault(z => z.Option == option.Schluessel)?.Wert ?? option.Vorgabe;
        return new ZeitplanOptionDto(option, wert, wert == option.Vorgabe);
    }

    /// <summary>Bildet einen Lauf mit seinem wirksamen Stand als Antwort ab.</summary>
    /// <param name="registrierung">Die Beschreibung des Laufs.</param>
    /// <param name="zeile">Die gespeicherte Überschreibung von Schalter und Takt, falls es eine gibt.</param>
    /// <param name="optionszeilen">Die gespeicherten Einstellungen des Laufs.</param>
    /// <param name="jetztUtc">Der Bezugszeitpunkt in UTC.</param>
    /// <returns>Der Lauf als Antwort.</returns>
    private ZeitplanAufgabeDto Dto(
        ZeitplanRegistrierung registrierung, Zeitplaneinstellung? zeile, IReadOnlyList<Zeitplanoption> optionszeilen, DateTime jetztUtc)
    {
        var aktiv = zeile?.Aktiv ?? registrierung.StandardAktiv;
        var takt = WirksamerTakt(registrierung, zeile);
        DateTime? naechster = aktiv
            ? CronExpression.Parse(takt.ZuCron()).GetNextOccurrence(jetztUtc, Zeitzone.Berlin)
            : null;
        return new ZeitplanAufgabeDto(
            registrierung.Schluessel, registrierung.Bezeichnung, registrierung.Beschreibung, aktiv, takt, TaktText.Beschreibe(takt),
            zeile?.Aktiv is null && zeile?.Haeufigkeit is null && !optionszeilen.Any(o => registrierung.Optionen.Any(b => b.Schluessel == o.Option)), naechster, zeile?.LetzterLauf, zeile?.LetzterLaufErfolgreich,
            zeile?.LetzteMeldung, laeufer.Laeuft(registrierung.Schluessel),
            [.. registrierung.Optionen.Select(o => OptionDto(o, optionszeilen))]);
    }
}
