using Fortissimo.Api.Benachrichtigungen;
using Fortissimo.Api.Common;
using Fortissimo.Api.Storage;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Mein;
using Fortissimo.Shared.Zusagen;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Mein;

/// Der eigene Bereich eines angemeldeten Mitglieds. Kein eigenes Repository: jede Methode
/// ist ein einzelner, ueberschaubarer Zugriff.
///
/// Jede oeffentliche Methode nimmt `userId` (die Token-Sub, siehe `User.Nutzlast().Sub`
/// im Controller) entgegen und leitet das Mitglied selbst daraus ab - niemals aus einem
/// URL-Parameter. Das ist die zentrale Sicherheitseigenschaft dieses Moduls: ein Mitglied
/// kann so nur an die eigenen Daten (oder die seiner ueber Erziehungsberechtigung
/// verknuepften Kinder) gelangen.
public sealed class MeinService(FortissimoDbContext db, BenachrichtigungService benachrichtigung, Konfiguration konfig,
    IStorage storage)
{
    /// Ein User muss nicht mit einem Mitglied verknuepft sein - dann liefert jeder
    /// /mein/*-Endpunkt diese Meldung.
    private const string KeinMitgliedVerknuepft = "Zu diesem Konto ist kein Mitglied verknüpft";

    private async Task<Mitglied> MeinMitglied(int userId) =>
        await db.Mitglieder.AsNoTracking().SingleOrDefaultAsync(m => m.UserId == userId)
            ?? throw HttpFehler.NichtGefunden(KeinMitgliedVerknuepft);

    /// Das eigene Mitglied plus alle ueber Erziehungsberechtigung verknuepften Kinder.
    private async Task<List<int>> ErlaubteMitgliedIds(int userId)
    {
        var mitglied = await MeinMitglied(userId);
        var kinder = await db.Erziehungsberechtigungen.AsNoTracking()
            .Where(e => e.ErziehungsberechtigterId == mitglied.Id)
            .Select(e => e.KindId)
            .ToListAsync();
        return [mitglied.Id, .. kinder];
    }

    /// "Ab heute" ausdruecklich in Europe/Berlin bestimmt, nicht per `DateTime.UtcNow.Date`
    /// - dieselbe Falle wie in Antwortfrist.cs, dort ausfuehrlich begruendet. `jetztUtc` als
    /// Parameter macht die Umrechnung unabhaengig von der Uhrzeit des Testlaufs.
    private static DateTime HeuteBerlin(DateTime jetztUtc) => Zeitzone.HeuteAlsUtcMitternacht(jetztUtc);

    public async Task<MeinProfilDto> GetProfil(int userId)
    {
        var mitglied = await db.Mitglieder.AsNoTracking()
            .Include(m => m.Mitgliedsstatus)
            .Include(m => m.Register)
            .Include(m => m.MitgliedProbenreihe).ThenInclude(z => z.Probenreihe)
            .Include(m => m.Instrumentenzuordnung).ThenInclude(z => z.Instrumententyp)
            .Include(m => m.Instrumentenzuordnung).ThenInclude(z => z.Vortragsart)
            .Include(m => m.User).ThenInclude(u => u!.PushAbo)
            .SingleOrDefaultAsync(m => m.UserId == userId)
            ?? throw HttpFehler.NichtGefunden(KeinMitgliedVerknuepft);

        var ausruestung = await db.Ausruestungsgegenstaende.AsNoTracking()
            .Include(a => a.Ausruestungstyp)
            .Where(a => a.AusgegebenAnMitgliedId == mitglied.Id && !a.Ausgemustert)
            .ToListAsync();

        var kinder = await db.Erziehungsberechtigungen.AsNoTracking()
            .Include(e => e.Kind)
            .Where(e => e.ErziehungsberechtigterId == mitglied.Id)
            .ToListAsync();

        return new MeinProfilDto(
            mitglied.Id, mitglied.Mitgliedsnummer, mitglied.Vorname, mitglied.Nachname, mitglied.Strasse,
            mitglied.Plz, mitglied.Ort, mitglied.Telefon, mitglied.Email, mitglied.Mitgliedsstatus.Wert,
            mitglied.Eintrittsdatum, mitglied.Register?.Wert, Probenreihentext(mitglied),
            mitglied.Instrumentenzuordnung.Select(z => new MeinInstrumentenzuordnungDto(z.Vortragsart.Wert, z.Instrumententyp.Wert, z.Stimme)).ToList(),
            ausruestung.Select(a => new MeinAusruestungDto(a.Id, a.Ausruestungstyp.Wert, a.Auspraegung, a.Ausgabedatum)).ToList(),
            kinder.Select(k => new MeinKindDto(k.Kind.Id, $"{k.Kind.Vorname} {k.Kind.Nachname}")).ToList(),
            mitglied.BenachrichtigungPerEmail, (mitglied.User?.PushAbo.Count ?? 0) > 0);
    }

    public async Task<MeinProfilDto> UpdateProfil(int userId, UpdateProfilDto dto)
    {
        var mitglied = await db.Mitglieder.SingleOrDefaultAsync(m => m.UserId == userId)
            ?? throw HttpFehler.NichtGefunden(KeinMitgliedVerknuepft);

        if (dto.Strasse.Gesetzt) mitglied.Strasse = dto.Strasse.Wert;
        if (dto.Plz.Gesetzt) mitglied.Plz = dto.Plz.Wert;
        if (dto.Ort.Gesetzt) mitglied.Ort = dto.Ort.Wert;
        if (dto.Telefon.Gesetzt) mitglied.Telefon = dto.Telefon.Wert;
        if (dto.Email.Gesetzt) mitglied.Email = dto.Email.Wert;
        if (dto.BenachrichtigungPerEmail.Gesetzt) mitglied.BenachrichtigungPerEmail = dto.BenachrichtigungPerEmail.Wert!.Value;
        await db.SaveChangesAsync();

        return await GetProfil(userId);
    }

    public async Task<List<MeinTerminDto>> GetTermine(int userId, DateTime? jetztUtc = null)
    {
        var mitglied = await MeinMitglied(userId);
        var erlaubteIds = await ErlaubteMitgliedIds(userId);
        var jetzt = jetztUtc ?? DateTime.UtcNow;
        var heute = HeuteBerlin(jetzt);

        var zusagen = await db.TerminZusagen.AsNoTracking()
            .Include(z => z.Mitglied)
            .Include(z => z.Termin).ThenInclude(t => t.Terminart)
            // Abgesagte Termine gehoeren nicht in den Feed (Nutzer am 2026-09-15: "es
            // duerfen nur ausstehende und nicht stornierte dort auftauchen"). Bis hierher
            // stand ein stornierter Auftritt weiter in der Liste, mit Zusagen-Knopf - und
            // zaehlte im Abzeichen der unteren Leiste als offene Antwort mit, weil dieses
            // aus derselben Liste gerechnet wird (MitgliedLayout.razor.cs).
            //
            // Der Zeitpunktfilter darueber deckt das NICHT ab: Ein Termin wird oft
            // storniert, waehrend er noch in der Zukunft liegt - genau dann ist er
            // sichtbar und genau dann faellt es auf.
            .Where(z => erlaubteIds.Contains(z.MitgliedId)
                     && z.Termin.Datum >= heute
                     && z.Termin.Status != TerminStatus.STORNIERT)
            // Zweites Kriterium, damit mehrere Zusagen zum selben Termin (eigene plus
            // Kinder) eine stabile Reihenfolge haben und nicht bei jedem Reload springen.
            .OrderBy(z => z.Termin.Datum).ThenBy(z => z.Id)
            .ToListAsync();

        return zusagen.Select(zusage =>
        {
            var fristEnde = Antwortfrist.Ende(zusage.Termin.Datum, zusage.Termin.ZusageAblaufdatum);
            return new MeinTerminDto(
                zusage.Id, zusage.Status, zusage.MitgliedId,
                zusage.MitgliedId == mitglied.Id ? null : $"{zusage.Mitglied.Vorname} {zusage.Mitglied.Nachname}",
                Antwortfrist.Stichtag(zusage.Termin.Datum, zusage.Termin.ZusageAblaufdatum),
                fristEnde >= jetzt,
                new MeinTerminInfoDto(
                    zusage.Termin.Id, zusage.Termin.Bezeichnung, zusage.Termin.Datum, zusage.Termin.Terminart.Wert,
                    zusage.Termin.Auftrittsort, zusage.Termin.AuftrittsortUhrzeit, zusage.Termin.Treffpunkt,
                    zusage.Termin.TreffpunktUhrzeit, zusage.Termin.DauerGesamtMinuten, zusage.Termin.DauerAuftrittMinuten,
                    zusage.Termin.Ablaufplan));
        }).ToList();
    }

    public async Task<ZusageDto> SetzeZusage(int userId, int zusageId, ZusageStatus status)
    {
        var zusage = await db.TerminZusagen.Include(z => z.Termin)
            .SingleOrDefaultAsync(z => z.Id == zusageId)
            ?? throw HttpFehler.NichtGefunden($"Zusage {zusageId} existiert nicht");

        var erlaubteIds = await ErlaubteMitgliedIds(userId);
        if (!erlaubteIds.Contains(zusage.MitgliedId))
            throw HttpFehler.Verboten("Diese Zusage gehört nicht zu deinem Konto");

        if (Antwortfrist.Ende(zusage.Termin.Datum, zusage.Termin.ZusageAblaufdatum) < DateTime.UtcNow)
            throw HttpFehler.Verboten("Die Antwortfrist ist abgelaufen. Änderungen nimmt jetzt nur noch die Verwaltung vor.");

        zusage.Status = status;
        await db.SaveChangesAsync();

        return new ZusageDto(zusage.Id, zusage.TerminId, zusage.MitgliedId, zusage.Uuid, zusage.Status);
    }

    /// Alle Probenreihen des Mitglieds in einer Zeile - seit dem 2026-09-15 koennen es
    /// mehrere sein (Ausbilder sind auf der Anfaenger- UND der Hauptprobe). Keine Reihe
    /// ergibt null, damit die Profilzeile weiterhin ihren Strich zeigt statt einer leeren
    /// Zeichenkette.
    private static string? Probenreihentext(Mitglied mitglied)
    {
        var namen = mitglied.MitgliedProbenreihe.Select(z => z.Probenreihe.Wert).OrderBy(w => w).ToList();
        return namen.Count == 0 ? null : string.Join(", ", namen);
    }

    /// **Eine Liste, kein einzelner Eintrag** (Aenderung vom 2026-09-15): Wer in zwei Reihen
    /// probt, soll auch beide Terminlisten sehen. Leer heisst "keiner Reihe zugeordnet" -
    /// die Seite zeigt dafuer ihren eigenen Satz, deshalb hier kein null mehr.
    public async Task<List<MeineProbenDto>> GetProben(int userId, DateTime? jetztUtc = null)
    {
        var mitglied = await MeinMitglied(userId);
        var reihenIds = await db.MitgliedProbenreihen.AsNoTracking()
            .Where(z => z.MitgliedId == mitglied.Id).Select(z => z.ProbenreiheId).ToListAsync();
        if (reihenIds.Count == 0) return [];

        var heute = HeuteBerlin(jetztUtc ?? DateTime.UtcNow);

        var probenreihen = await db.Probenreihen.AsNoTracking()
            .Include(p => p.Einzelprobe.Where(e => e.Datum >= heute).OrderBy(e => e.Datum))
            .Where(p => reihenIds.Contains(p.Id))
            .OrderBy(p => p.Sortierung).ThenBy(p => p.Wert)
            .ToListAsync();

        return [.. probenreihen.Select(probenreihe => new MeineProbenDto(
            probenreihe.Id, probenreihe.Wert, probenreihe.Wochentag, probenreihe.Startzeit, probenreihe.Endzeit,
            probenreihe.Probenort,
            [.. probenreihe.Einzelprobe.Select(e => new MeineEinzelprobeDto(
                e.Id, e.Datum, e.Status, e.AbweichenderProbenort, e.SonderausruestungsHinweis, e.Probenplan))]))];
    }

    /// Der Termin als Kalendereintrag zum Uebernehmen ins Telefon.
    ///
    /// Geht ueber die Zusage-Id und nicht ueber die Termin-Id: So gilt dieselbe
    /// Sichtbarkeitsregel wie fuer den Terminfeed - man bekommt nur, was einem (oder
    /// dem eigenen Kind) auch angeboten wurde.
    ///
    /// **Stornierte ausdruecklich mit ausgeschlossen**, damit dieser Satz wahr bleibt:
    /// Seit der Feed sie weglaesst, waere ein Kalendereintrag dazu ein Weg an der
    /// Sichtbarkeitsregel vorbei - und traegt einen abgesagten Auftritt in den Kalender
    /// eines Mitglieds, wo ihn niemand wieder herausnimmt.
    public async Task<string> GetTerminKalender(int userId, int zusageId)
    {
        var erlaubteIds = await ErlaubteMitgliedIds(userId);
        var zusage = await db.TerminZusagen.AsNoTracking().Include(z => z.Termin)
            .FirstOrDefaultAsync(z => z.Id == zusageId
                                   && erlaubteIds.Contains(z.MitgliedId)
                                   && z.Termin.Status != TerminStatus.STORNIERT)
            ?? throw HttpFehler.NichtGefunden($"Termin {zusageId} existiert nicht");

        return Kalender.ErzeugeIcs(zusage.Termin, konfig.Vereinsname);
    }

    /// Das Mitgliederverzeichnis fuer die Empfaengerauswahl.
    ///
    /// Bewusst sparsam: Name und Register, mehr braucht man nicht, um jemanden
    /// anzuschreiben. Adressen, Telefonnummern und Geburtsdaten gehen ein Mitglied
    /// nichts an - die stehen in der Mitgliederverwaltung und bleiben dort. Ausgetretene
    /// erscheinen nicht. Kein `MeinMitglied`-Aufruf: jeder angemeldete Benutzer darf das
    /// Verzeichnis sehen, unabhaengig davon, ob sein Konto mit einem Mitglied verknuepft ist.
    public async Task<List<MeinVerzeichnisEintragDto>> GetVerzeichnis(DateTime? jetztUtc = null)
    {
        var heute = HeuteBerlin(jetztUtc ?? DateTime.UtcNow);

        var mitglieder = await db.Mitglieder.AsNoTracking()
            .Include(m => m.Register)
            .Where(m => m.Austrittsdatum == null || m.Austrittsdatum >= heute)
            .OrderBy(m => m.Nachname).ThenBy(m => m.Vorname)
            .ToListAsync();

        return mitglieder.Select(m => new MeinVerzeichnisEintragDto(
            m.Id, m.Vorname, m.Nachname, m.Register is null ? null : new MeinVerzeichnisRegisterDto(m.Register.Wert))).ToList();
    }

    /// Eine Nachricht, die ein Mitglied selbst schreibt. Absender ist der anmeldende
    /// Benutzer, sein Reply-To traegt die Zustellschicht ein (siehe
    /// BenachrichtigungService).
    public async Task<MeineGesendeteNachrichtDto> SendeNachricht(int userId, CreateMeineNachrichtDto dto)
    {
        // Wirft, wenn dem Konto kein Mitglied zugeordnet ist.
        await MeinMitglied(userId);

        var vorhandeneIds = await db.Mitglieder.AsNoTracking()
            .Where(m => dto.EmpfaengerMitgliedIds.Contains(m.Id))
            .Select(m => m.Id)
            .ToListAsync();

        if (vorhandeneIds.Count != dto.EmpfaengerMitgliedIds.Count)
            // Nicht stillschweigend verschlucken: Der Absender soll erfahren, dass nicht
            // alle erreicht wurden, statt es zu glauben.
            throw HttpFehler.Ungueltig("Mindestens ein Empfänger existiert nicht");

        var nachricht = new Nachricht
        {
            Betreff = dto.Betreff,
            Text = dto.Text,
            Kanaele = dto.Kanaele.ToArray(),
            ErstelltVonUserId = userId,
            NachrichtEmpfaenger = dto.EmpfaengerMitgliedIds.Select(id => new NachrichtEmpfaenger { MitgliedId = id }).ToList(),
        };
        db.Nachrichten.Add(nachricht);
        await db.SaveChangesAsync();

        await benachrichtigung.Zustellen(nachricht.Id);

        return new MeineGesendeteNachrichtDto(nachricht.Id, nachricht.Betreff, nachricht.Text, [.. nachricht.Kanaele], nachricht.ErstelltVonUserId, nachricht.CreatedAt);
    }

    public async Task<List<MeineNachrichtDto>> GetNachrichten(int userId)
    {
        var mitglied = await MeinMitglied(userId);

        var empfangen = await db.NachrichtEmpfaenger.AsNoTracking()
            .Include(e => e.Nachricht).ThenInclude(n => n.ErstelltVonUser)
            .Where(e => e.MitgliedId == mitglied.Id)
            .OrderByDescending(e => e.Nachricht.CreatedAt)
            .ToListAsync();

        return empfangen.Select(e => new MeineNachrichtDto(
            e.Nachricht.Id, e.Nachricht.Betreff, e.Nachricht.Text, e.Nachricht.CreatedAt,
            // Erinnerungen haben keinen menschlichen Absender - ohne Ersatz stuerzte die
            // Postfachansicht bei ALLEN Nachrichten des Mitglieds ab, nicht nur bei dieser.
            e.Nachricht.ErstelltVonUser?.Email ?? "Automatische Nachricht")).ToList();
    }

    // --- Das Notenarchiv, lesend (Nutzer am 2026-09-19) ---
    //
    // "Alle Mitglieder benötigen lesenden Zugriff auf die Notendatenbank und auch die damit
    // verbundenen Dateien - allerdings dürfen die nichts hochladen."
    //
    // Deshalb liegt das hier und nicht als geöffneter `/musikstuecke`-Endpunkt: Dort müsste
    // je Methode eine Rolle stehen, und die nächste hinzugefügte Methode wäre standardmäßig
    // offen. Hier gibt es nur Lesen - schreiben kann dieser Controller gar nicht.

    /// Das Notenarchiv, wie ein Mitglied es sieht: alle Stücke mit ihren Noten-Dateien.
    ///
    /// Anders als die übrigen `/mein/*`-Abfragen hängt das an KEINEM Mitglied - Noten
    /// gehören dem Verein, nicht einer Person. Die Schranke ist die Anmeldung.
    public async Task<List<MeinMusikstueckDto>> GetNoten()
    {
        var stuecke = await db.Musikstuecke
            .AsNoTracking()
            .OrderBy(m => m.Titel)
            .Select(m => new
            {
                m.Id, m.Titel, m.Komponist, m.Arrangeur, m.Verlag, m.Repertoire,
                m.Schwierigkeitsgrad, m.DauerMinuten, m.Taktart, m.Tonart,
                Genre = m.Genre != null ? m.Genre.Wert : null,
                Vortragsart = m.Vortragsart.Wert,
            })
            .ToListAsync();

        // Die Dateien in EINER Abfrage statt je Stück - sonst wären es bei 130 Stücken 131.
        var dateien = await db.DateianhangVerknuepfungen
            .AsNoTracking()
            .Where(v => v.EntityType == NotenEntitaet)
            .Select(v => new
            {
                v.EntityId,
                Datei = new MeineNotendateiDto(v.Dateianhang.Id, v.Dateianhang.Dateiname,
                    v.Dateianhang.MimeType, v.Dateianhang.GroesseBytes),
            })
            .ToListAsync();

        var jeStueck = dateien.GroupBy(z => z.EntityId)
            .ToDictionary(g => g.Key, g => g.Select(z => z.Datei).OrderBy(d => d.Dateiname).ToList());

        return [.. stuecke.Select(m => new MeinMusikstueckDto(
            m.Id, m.Titel, m.Komponist, m.Arrangeur, m.Verlag, m.Genre, m.Vortragsart,
            m.Repertoire, m.Schwierigkeitsgrad, m.DauerMinuten, m.Taktart, m.Tonart,
            jeStueck.GetValueOrDefault(m.Id, [])))];
    }

    /// Der Entitätstyp, unter dem Noten-Dateien verknüpft sind. Als Konstante, weil daran
    /// die einzige Schranke dieses Zugriffs hängt.
    private const string NotenEntitaet = "Musikstueck";

    /// Gibt den Ablageschlüssel einer Notendatei heraus - **nur**, wenn sie tatsächlich an
    /// einem Musikstück hängt.
    ///
    /// **Das ist die Sicherheitsprüfung des ganzen Zugriffs.** Ohne sie wäre der Endpunkt
    /// ein Weg an der Dateiverwaltung vorbei: Ids sind fortlaufend, und wer 1..n durchgeht,
    /// bekäme Rechnungen, Spielaufträge und die Dateien anderer Mitglieder. Geprüft wird
    /// nicht, ob die Datei existiert, sondern ob sie NOTE ist.
    public Task LadeNotendatei(string storageKey, Stream ziel) => storage.Lade(storageKey, ziel);

    public async Task<(string StorageKey, string Dateiname, string MimeType)> NotendateiZumLesen(int dateiId)
    {
        var treffer = await db.DateianhangVerknuepfungen
            .AsNoTracking()
            .Where(v => v.DateianhangId == dateiId && v.EntityType == NotenEntitaet)
            .Select(v => new { v.Dateianhang.StorageKey, v.Dateianhang.Dateiname, v.Dateianhang.MimeType })
            .FirstOrDefaultAsync()
            ?? throw HttpFehler.NichtGefunden("Diese Datei gehört nicht zum Notenarchiv");

        return (treffer.StorageKey, treffer.Dateiname, treffer.MimeType);
    }
}
