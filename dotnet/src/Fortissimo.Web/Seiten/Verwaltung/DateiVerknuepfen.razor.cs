using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Web.Api;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class DateiVerknuepfen
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    [Parameter] public int Id { get; set; }

    [SupplyParameterFromQuery(Name = "zurueck")] private string? ZurueckAusAdresse { get; set; }

    private string Ziel => string.IsNullOrWhiteSpace(ZurueckAusAdresse) ? "/dateien" : ZurueckAusAdresse;

    private DateianhangDto? anhang;
    private bool laeuft = true;
    private string? fehler;

    protected override async Task OnParametersSetAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => anhang = await Api.Dateianhang(Id));
        laeuft = false;
    }
}
