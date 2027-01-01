using Fortissimo.Shared.Version;
using Fortissimo.Web.Api;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Bausteine;

/// Versionsnummer und Urheberrechtsvermerk am Fuss der Seitenleiste.
public partial class Sidebarfuss
{
    [Inject] private Vereinsangaben Angaben { get; set; } = null!;

    private VersionsInfo? version;

    /// Das laufende Jahr statt einer eingetragenen Zahl: Ein Vermerk, der zum Jahreswechsel
    /// veraltet, muesste jedes Jahr von Hand nachgezogen werden - und wuerde es nicht.
    private static int Jahr => DateTime.Now.Year;

    /// Die Nummer kommt vom Backend (GET /version, dort einmal beim Start aus der Datei
    /// VERSION gelesen) - nicht aus der Assembly der Oberflaeche: Bei einem halben Rollout
    /// stuende dort eine andere Zahl als im laufenden Backend.
    ///
    /// Ueber `Vereinsangaben` statt unmittelbar ueber `Api`: Die Kopfleiste braucht aus
    /// derselben Antwort den Vereinsnamen, und beide stehen nebeneinander. Bleibt die
    /// Antwort aus, bleibt die Zeile weg - eine Fehleranzeige in der Seitenleiste waere
    /// fuer einen Nebenwert unangemessen.
    protected override async Task OnInitializedAsync() => version = await Angaben.Hole();
}
