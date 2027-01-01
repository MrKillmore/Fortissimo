using Fortissimo.Web.Auth;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Bausteine;

/// <summary>
/// Weist den angemeldeten Benutzer nach einer Änderung der Anwendung aktiv auf „Was ist neu“ hin: Beim ersten Öffnen danach landet er dort.
/// </summary>
/// <remarks>
/// Gemerkt wird je Benutzer am Server (<c>GET version/neuigkeiten</c>). Die Seite „Was ist neu“ meldet beim Öffnen, dass sie gesehen wurde;
/// danach kommt der Hinweis erst mit der nächsten Änderung wieder. Je Sitzung der App wird nur einmal gefragt, damit Benutzer später
/// nicht bei jedem Seitenwechsel umgeleitet werden. Ein Fehler beim Fragen bleibt still: Der Hinweis ist eine Zugabe und darf nichts blockieren.
/// </remarks>
public partial class NeuigkeitenWache
{
    private const string Ziel = "changelog";

    // Voll qualifiziert: "Api" ist zugleich Namensraum und Klasse darin.
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private FortissimoAuthStateProvider Zustand { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    // Je Browsersitzung der App; der Benutzer wird mitgemerkt, damit ein Wechsel des Kontos neu fragt.
    private static int? gefragtFuer;

    /// <summary>
    /// Vergisst, für wen schon gefragt wurde, damit die Wache beim nächsten Rendern neu fragt (für Tests).
    /// </summary>
    public static void Zuruecksetzen() => gefragtFuer = null;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        if (Zustand.Nutzlast is not { MussPasswortAendern: false } nutzlast || gefragtFuer == nutzlast.Sub) return;
        gefragtFuer = nutzlast.Sub;

        try
        {
            var antwort = await Api.Neuigkeiten();
            if (antwort.Zeigen && !AufDerZielseite) Navigation.NavigateTo("/" + Ziel, replace: true);
        }
        catch (Exception)
        {
            // Absichtlich still, siehe Bemerkung an der Klasse.
        }
    }

    private bool AufDerZielseite =>
        Navigation.ToBaseRelativePath(Navigation.Uri).Split('?', '#')[0].TrimEnd('/') == Ziel;
}
