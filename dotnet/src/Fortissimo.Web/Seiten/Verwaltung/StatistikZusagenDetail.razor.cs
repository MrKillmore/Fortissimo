using Fortissimo.Shared;
using Fortissimo.Shared.Statistik;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

/// <summary>Represents the page that lists the invitations behind a member's quota.</summary>
public partial class StatistikZusagenDetail
{
    /// <summary>Gets or sets the client of the API.</summary>
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    /// <summary>Gets or sets the navigation service.</summary>
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    /// <summary>Gets or sets the member whose invitations are listed.</summary>
    [Parameter] public int MitgliedId { get; set; }

    /// <summary>Gets or sets which invitations are listed, as written in the address.</summary>
    [SupplyParameterFromQuery(Name = "art")] public string? Art { get; set; }

    /// <summary>The loaded invitations.</summary>
    private ZusagenDetailDto? daten;

    /// <summary>Whether the page is loading.</summary>
    private bool laeuft = true;

    /// <summary>The message of a failed request.</summary>
    private string? fehler;

    /// <summary>Gets the requested kind; an unknown value means all invitations.</summary>
    private ZusagenDetailArt Auswahl =>
        Enum.TryParse<ZusagenDetailArt>(Art, ignoreCase: true, out var art) ? art : ZusagenDetailArt.Zusagen;

    /// <summary>The columns of the table.</summary>
    private static readonly IReadOnlyList<Spalte<ZusageDetailZeileDto>> Spalten =
    [
        new("Datum", z => Anzeige.Tagesdatum(z.Datum), Sortwert: z => z.Datum),
        new("Termin", z => z.Bezeichnung),
        new("Zusage", z => Antwort(z.Status)),
        new("anwesend", z => z.Anwesend ? "ja" : "nein") { Inhalt = Anwesenheit },
    ];

    /// <inheritdoc/>
    protected override async Task OnParametersSetAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => daten = await Api.StatistikZusagenDetail(MitgliedId, Auswahl));
        laeuft = false;
    }

    /// <summary>Returns the address of the page for another member.</summary>
    /// <param name="mitgliedId">The member.</param>
    /// <returns>The relative address.</returns>
    private string Adresse(int mitgliedId) => $"/statistik/zuverlaessigkeit/{mitgliedId}?art={Auswahl}";

    /// <summary>Opens an appointment and remembers the way back.</summary>
    /// <param name="zeile">The chosen row.</param>
    private void Oeffnen(ZusageDetailZeileDto zeile) =>
        Navigation.NavigateTo($"/termine/{zeile.TerminId}/bearbeiten?zurueck={Uri.EscapeDataString(Adresse(MitgliedId))}");

    /// <summary>Describes the figure behind the list.</summary>
    /// <param name="d">The loaded invitations.</param>
    /// <returns>The description.</returns>
    private string Verhaeltnis(ZusagenDetailDto d) => Auswahl == ZusagenDetailArt.Fehlt
        ? $"{d.Zaehler} von {d.Nenner} Zusagen nicht erschienen"
        : $"{d.Zaehler} von {d.Nenner} Anfragen zugesagt";

    /// <summary>Returns the German word for an answer.</summary>
    /// <param name="status">The answer.</param>
    /// <returns>The word.</returns>
    private static string Antwort(ZusageStatus status) => status switch
    {
        ZusageStatus.ZUGESAGT => "zugesagt",
        ZusageStatus.ABGESAGT => "abgesagt",
        _ => "offen",
    };

    /// <summary>Renders the attendance; an absence despite acceptance stands out.</summary>
    private static RenderFragment<ZusageDetailZeileDto> Anwesenheit => zeile => builder =>
    {
        builder.OpenElement(0, "span");
        if (zeile is { Status: ZusageStatus.ZUGESAGT, Anwesend: false })
            builder.AddAttribute(1, "class", "mud-error-text");
        builder.AddContent(2, zeile.Anwesend ? "ja" : "nein");
        builder.CloseElement();
    };
}
