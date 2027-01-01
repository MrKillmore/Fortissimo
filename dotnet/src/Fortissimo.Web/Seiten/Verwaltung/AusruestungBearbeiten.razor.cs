using Fortissimo.Shared.Ausruestungsgegenstaende;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class AusruestungBearbeiten
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    [Parameter] public int Id { get; set; }

    private AusruestungsgegenstandDto? stueck;
    private IReadOnlyList<Auswahleintrag> typen = [];
    private IReadOnlyList<Auswahleintrag> instrumententypen = [];
    private IReadOnlyList<Auswahleintrag> mitglieder = [];
    private bool laeuft = true;
    private string? fehler;

    /// Ein Gegenstand hat keinen eigenen Namen - Typ und Inventarnummer treten an seine
    /// Stelle, wie in der Liste und im Dateibrowser.
    private string titel
    {
        get
        {
            if (stueck is not { } s) return "Ausrüstung";
            var art = typen.FirstOrDefault(t => t.Id == s.AusruestungstypId)?.Text ?? "Gegenstand";
            return $"{art} {s.Inventarnummer ?? ""}".Trim();
        }
    }

    protected override async Task OnParametersSetAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            // Es gibt kein GET /ausruestungsgegenstaende/{id} - die Liste holen und den
            // eigenen heraussuchen, wie beim Instrumententyp.
            stueck = (await Api.Ausruestungsgegenstaende()).FirstOrDefault(s => s.Id == Id);
            typen = Auswahleintrag.Aus(await Api.Stammdaten("ausruestungstypen", auchInaktive: true),
                stueck?.AusruestungstypId, t => t.Id, t => t.Aktiv, t => t.Wert, t => t.Sortierung);
            instrumententypen = Auswahleintrag.Aus(await Api.Instrumententypen(),
                stueck?.InstrumententypId, t => t.Id, t => t.Aktiv, t => t.Wert, t => t.Sortierung);
            mitglieder = [.. (await Api.Mitglieder()).Select(m => new Auswahleintrag(m.Id, $"{m.Vorname} {m.Nachname}"))];
        });
        laeuft = false;
    }
}
