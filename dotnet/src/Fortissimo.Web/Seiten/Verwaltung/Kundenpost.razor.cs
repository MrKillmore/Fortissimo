using Fortissimo.Shared;
using Fortissimo.Shared.Kundenpost;
using Fortissimo.Web.Common;
using Fortissimo.Web.Api;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class Kundenpost
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    [Parameter] public int TerminId { get; set; }

    /// Als Zeichenkette im Pfad, weil eine Route keinen Aufzaehlungstyp binden kann -
    /// "rechnung" oder "spielauftrag".
    [Parameter] public string Art { get; set; } = "";

    [Parameter] public int VorgangId { get; set; }

    private Kundenpostart Postart =>
        Art.Equals("rechnung", StringComparison.OrdinalIgnoreCase) ? Kundenpostart.Rechnung : Kundenpostart.Spielauftrag;

    /// Zurueck auf den Abrechnungsreiter des Termins, von dem der Vorgang stammt.
    private string Ziel => $"/termine/{TerminId}/bearbeiten";

    private MailentwurfDto? entwurf;
    private bool laeuft = true;
    private string? fehler;

    protected override async Task OnParametersSetAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => entwurf = await Api.Mailentwurf(Postart, VorgangId));
        laeuft = false;
    }
}
