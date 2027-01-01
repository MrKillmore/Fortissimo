using Fortissimo.Shared.Mitglieder;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

/// <summary>
/// Die Liste der Vereinsjubiläen (Jahre laut Optionen) aktiver Mitglieder für das laufende und das nächste Jahr; ausdruckbar.
/// </summary>
public partial class Jubilaeen
{
    // Voll qualifiziert: "Api" ist zugleich Namensraum und Klasse darin.
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    private List<JubilaeumDto> jubilaeen = [];
    private bool laeuft = true;
    private string? fehler;

    /// <summary>The configured anniversary years; empty until they are loaded or if they cannot be loaded.</summary>
    private List<int> jahre = [];

    /// <summary>Gets the line below the page title, which names the configured years.</summary>
    private string Untertitel => jahre.Count == 0
        ? "In diesem und im nächsten Jahr"
        : $"{Aufzaehlung(jahre)} Jahre im Verein – in diesem und im nächsten Jahr";

    private static string Aufzaehlung(List<int> werte) =>
        werte.Count == 1 ? $"{werte[0]}" : $"{string.Join(", ", werte.SkipLast(1))} und {werte[^1]}";

    private static readonly IReadOnlyList<Spalte<JubilaeumDto>> Spalten =
    [
        new("Jahr", j => j.Jahr.ToString(), Sortwert: j => j.Jahr),
        new("Jubiläum", j => $"{j.Jahre} Jahre", Sortwert: j => j.Jahre),
        new("Name", j => $"{j.Nachname}, {j.Vorname}"),
        new("Eintritt", j => Anzeige.Tagesdatum(j.Eintrittsdatum), Sortwert: j => j.Eintrittsdatum),
    ];

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            jubilaeen = await Api.Jubilaeen();
            jahre = (await Api.Optionen()).Jubilaeumsjahre;
        });
        laeuft = false;
    }

    private static int KennungVon(JubilaeumDto j) => j.MitgliedId * 10000 + j.Jahr;

    private void Oeffnen(JubilaeumDto j) => Navigation.NavigateTo($"/mitglieder/{j.MitgliedId}/bearbeiten");
}
