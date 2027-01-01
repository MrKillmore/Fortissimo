using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

/// Die Vortragsarten laedt die SEITE, nicht das Formular: Sie sind eine Nachschlageliste,
/// und das Formular soll sie bekommen, nicht besorgen - so wie es die Liste bisher dem
/// Dialog mitgab.
public partial class InstrumententypNeu
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    private List<StammdatenWertDto> vortragsarten = [];
    private bool laeuft = true;
    private string? fehler;

    protected override async Task OnInitializedAsync()
    {
        fehler = await Ladehelfer.Fehlermeldung(async () =>
            vortragsarten = await Api.Stammdaten("vortragsarten"));
        laeuft = false;
    }
}
