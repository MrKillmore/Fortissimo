using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class DateiBearbeiten
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    [Parameter] public int Id { get; set; }

    /// Wohin es nach dem Speichern zurueckgeht. Ohne Angabe in den Dateibrowser - die eine
    /// Seite, auf der jede Datei zu finden ist.
    [SupplyParameterFromQuery(Name = "zurueck")] private string? ZurueckAusAdresse { get; set; }

    private string Ziel => string.IsNullOrWhiteSpace(ZurueckAusAdresse) ? "/dateien" : ZurueckAusAdresse;

    private DateianhangDto? anhang;
    private IReadOnlyList<Auswahleintrag> kategorien = [];
    private bool laeuft = true;
    private string? fehler;

    protected override async Task OnParametersSetAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            anhang = await Api.Dateianhang(Id);
            kategorien = Auswahleintrag.Aus(await Api.Stammdaten("dateikategorien", auchInaktive: true),
                anhang.KategorieId, k => k.Id, k => k.Aktiv, k => k.Wert, k => k.Sortierung);
        });
        laeuft = false;
    }
}
