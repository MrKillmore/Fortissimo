using Fortissimo.Shared.Ausruestungsgegenstaende;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

/// Die drei Nachschlagelisten laedt die SEITE, nicht das Formular - so wie die Liste sie
/// bisher dem Dialog mitgab.
public partial class AusruestungNeu
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    private IReadOnlyList<Auswahleintrag> typen = [];
    private IReadOnlyList<Auswahleintrag> instrumententypen = [];
    private IReadOnlyList<Auswahleintrag> mitglieder = [];
    private bool laeuft = true;
    private string? fehler;

    protected override async Task OnInitializedAsync()
    {
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            typen = Auswahleintrag.Aus(await Api.Stammdaten("ausruestungstypen", auchInaktive: true),
                null, t => t.Id, t => t.Aktiv, t => t.Wert, t => t.Sortierung);
            instrumententypen = Auswahleintrag.Aus(await Api.Instrumententypen(),
                null, t => t.Id, t => t.Aktiv, t => t.Wert, t => t.Sortierung);
            mitglieder = [.. (await Api.Mitglieder()).Select(m => new Auswahleintrag(m.Id, $"{m.Vorname} {m.Nachname}"))];
        });
        laeuft = false;
    }
}
