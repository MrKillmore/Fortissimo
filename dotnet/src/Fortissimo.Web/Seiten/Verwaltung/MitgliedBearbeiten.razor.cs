using Fortissimo.Shared.Mitglieder;
using Fortissimo.Web.Api;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class MitgliedBearbeiten
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    [Parameter] public int Id { get; set; }

    private MitgliedDto? mitglied;
    private bool laeuft = true;
    private string? fehler;

    /// Der gewaehlte Reiter, ueber das Blaettern zum naechsten Mitglied hinweg - siehe den
    /// Kommentar an der Reiterleiste in MitgliedBearbeiten.razor.
    private int panelIndex;

    private string Anzeigename =>
        mitglied is null ? "Mitglied" : $"{mitglied.Vorname} {mitglied.Nachname}".Trim();

    /// Als Methodengruppe, nicht als Lambda im Markup (CS8917, siehe Tabelle.Kennung).
    private static string ZielFuer(int id) => $"/mitglieder/{id}/bearbeiten";

    private async Task<IReadOnlyList<int>> AlleKennungen() => [.. (await Api.Mitglieder()).Select(m => m.Id)];

    /// OnParametersSetAsync, nicht OnInitializedAsync: Ein Klick auf "nächster Eintrag"
    /// wechselt nur den Routenparameter, die Komponente bleibt dieselbe.
    protected override async Task OnParametersSetAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => mitglied = await Api.Mitglied(Id));
        laeuft = false;
    }
}
