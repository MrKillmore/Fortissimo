using Fortissimo.Web.Auth;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Bausteine;

/// Fuehrt zur Anmeldeseite, sobald die Sitzung endet - waehrend die Anwendung laeuft.
///
/// **Warum das noetig ist.** `Routes.razor` hat einen `NotAuthorized`-Zweig, der auf
/// `/anmelden` umleitet, und der greift auch: beim Laden der Seite. Endet die Sitzung
/// dagegen MITTEN im Betrieb - weil das Token entwertet wurde -, bewertet
/// `AuthorizeRouteView` die schon gerenderte Seite nicht neu. Der Benutzer blieb dann auf
/// einer Seite stehen, deren Listen leer bleiben, mit der Meldung „Bitte melde dich erneut
/// an." und ohne Weg dorthin. Am 2026-09-16 im Browser nachgemessen: auch ein Klick auf
/// einen anderen Sidebar-Punkt aenderte daran nichts, erst ein Neuladen half.
///
/// Vorher fiel das kaum auf: Ein Zugriffstoken galt seine vollen 15 Minuten, und danach
/// war der Benutzer meist ohnehin weg. Seit `Tokenwache` ein entwertetes Token SOFORT
/// abweist (B-12), ist es der Normalfall - jeder Passwortwechsel loest es aus.
///
/// Der Baustein haengt an `TokenSpeicher.Geaendert` statt an `AuthenticationStateChanged`:
/// Dort entsteht der Wechsel, und die Bedingung ist mit einem Blick zu lesen - der Zugang
/// ist weg, also zur Anmeldung.
public partial class Abmeldewache : IDisposable
{
    [Inject] private TokenSpeicher Speicher { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    /// Die Seiten, die ohne Anmeldung erreichbar sind. Von ihnen darf niemand weggeschoben
    /// werden: Wer gerade auf `/anmelden` steht oder ueber `/zusage/…` als Gast antwortet,
    /// hat kein Token und braucht keines.
    private static readonly string[] OhneAnmeldung =
        ["/anmelden", "/passwort-vergessen", "/passwort-zuruecksetzen", "/zusage"];

    protected override void OnInitialized() => Speicher.Geaendert += Pruefe;

    private void Pruefe()
    {
        if (Speicher.Zugang is not null) return;

        var pfad = "/" + Navigation.ToBaseRelativePath(Navigation.Uri).Split('?')[0].TrimEnd('/');
        if (OhneAnmeldung.Any(o => pfad.StartsWith(o, StringComparison.OrdinalIgnoreCase))) return;

        // InvokeAsync: Das Ereignis kommt aus dem Renderlauf einer anderen Komponente -
        // dieselbe Ueberlegung wie beim Ladeabzeichen in VerwaltungLayout.
        InvokeAsync(() => Navigation.NavigateTo("/anmelden", replace: true));
    }

    public void Dispose() => Speicher.Geaendert -= Pruefe;
}
