using Fortissimo.Shared.Einzelproben;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class Probenanwesenheit
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    [Parameter] public int Id { get; set; }

    private EinzelprobeDto? probe;
    private List<MitgliedDto> mitglieder = [];
    private List<Fortissimo.Shared.Stammdaten.StammdatenWertDto> aemter = [];

    /// **NICHT `readonly`, und nie in place geleert**: `MudTable` reicht DIESELBE Instanz
    /// zurueck, ein `Clear()` darauf leert die Auswahl, die die Tabelle gerade anzeigt.
    /// Deshalb wird die Referenz uebernommen, statt eine eigene Menge nachzufuehren.
    private HashSet<MitgliedDto> anwesende = [];
    private bool laeuft = true;
    private bool speichert;
    private string? fehler;
    private int zuletztGeladen;

    private string Titel => probe is { } p ? $"Anwesenheit – {Anzeige.TagesdatumLang(p.Datum)}" : "Anwesenheit";

    private string? Untertitel =>
        probe?.Status == Fortissimo.Shared.EinzelprobeStatus.AUSGEFALLEN
            ? "Diese Probe ist als ausgefallen vermerkt."
            : null;

    private List<Spalte<MitgliedDto>> Spalten =>
    [
        new("Name", m => $"{m.Vorname} {m.Nachname}", Sortwert: m => $"{m.Nachname} {m.Vorname}"),
        new("Mitgliedsnummer", m => m.Mitgliedsnummer ?? "–", StandardVerborgen: true),
        new("Ämter", m => Aemtertext(m), StandardVerborgen: true),
    ];

    protected override async Task OnParametersSetAsync()
    {
        if (Id == zuletztGeladen) return;
        zuletztGeladen = Id;
        await Laden();
    }

    /// Alle drei Abrufe im Hauptblock, keiner unter `Notfalls`: Ohne die Probe gibt es
    /// keinen Titel und keine Probenreihe, ohne die Mitglieder keine Liste, und ohne die
    /// Anwesenheitsliste stuenden ALLE Haken auf leer - ein Speichern danach traege jede
    /// Anwesenheit aus. Diese Stelle gehoert gemeldet statt stumm geschluckt.
    private async Task Laden()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            probe = await Api.Einzelprobe(Id);
            var alle = await Api.Mitglieder();
            // Fuer die Aemter-Spalte: ohne die Namen stuenden dort blosse Ids.
            aemter = await Api.Stammdaten("aemter", auchInaktive: true);
            // Nur die Mitglieder DIESER Probenreihe. Wer in keiner Reihe ist, taucht
            // nirgends auf; das ist die Absicht.
            mitglieder = [.. alle.Where(m => m.Probenreihen.Any(z => z.ProbenreiheId == probe.ProbenreiheId))];
            var ids = await Api.ProbenAnwesenheit(Id);
            // Eine NEUE Instanz, nicht `Clear()` plus `Add` - siehe den Kommentar am Feld.
            anwesende = [.. mitglieder.Where(m => ids.Contains(m.Id))];
        });
        laeuft = false;
    }

    /// Die Referenz unveraendert uebernehmen - siehe den Kommentar am Feld.
    private void AuswahlGeaendert(HashSet<MitgliedDto> neu) => anwesende = neu;

    /// PUT, nicht PATCH: Was nicht in der Liste steht, war nicht da. Nach Id sortiert,
    /// damit der Rumpf zusicherbar ist (ein HashSet gibt seine Eintraege in
    /// Einfuegereihenfolge, und die haengt daran, in welcher Reihenfolge geklickt wurde).
    private async Task Speichern()
    {
        speichert = true;
        try
        {
            await Api.ProbenAnwesenheitSetzen(Id, [.. anwesende.Select(m => m.Id).Order()]);
            Rueckmeldung.Erfolg("Anwesenheit gespeichert.");
        }
        catch (ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
        }
        catch (Exception)
        {
            Rueckmeldung.Fehler("Die Anwesenheit konnte nicht gespeichert werden.");
        }
        finally
        {
            speichert = false;
        }
    }

    /// Die Aemter eines Mitglieds als Text. Loest das fruehere Ja/Nein der Spalte
    /// "Ausbilder" ab: Das Kennzeichen ist seit dem 2026-09-15 ein Amt unter anderen, und
    /// wer die Anwesenheit fuehrt, sieht hier gleich, wer Ausbilder und wer Registerfuehrer
    /// ist.
    private string Aemtertext(MitgliedDto m)
    {
        var namen = m.Aemter
            .Select(z => aemter.FirstOrDefault(a => a.Id == z.AmtId)?.Wert ?? $"#{z.AmtId}")
            .OrderBy(n => n, StringComparer.CurrentCulture)
            .ToList();
        return namen.Count == 0 ? "–" : string.Join(", ", namen);
    }
}
