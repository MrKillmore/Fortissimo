using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Tests.Seiten;

/// Abschlusspruefung 4b, KLEIN 9: `VerwaltungAutorisierungTests` haelt `[Authorize]` nur fuer
/// den Ordner Seiten/Verwaltung strukturell fest - dort sitzt das Attribut einmal in
/// `_Imports.razor` (WICHTIG 1 der Abschlusspruefung von Teilplan 4a). Der Mitgliederbereich
/// (Seiten/Mein) traegt es dagegen weiterhin an jeder Seite einzeln, und bislang sicherte
/// kein Test zu, dass eine kuenftige Seite es nicht vergisst. Dieser Test laeuft ueber JEDE
/// routbare Komponente der gesamten Anwendung (nicht nur Verwaltung) und verlangt
/// `[Authorize]`, mit einer ausdruecklichen, kommentierten Ausnahmeliste fuer das, was
/// oeffentlich bleiben muss.
public class AutorisierungTests
{
    /// Wer oeffentlich bleiben MUSS: die Anmeldeseite selbst - sie ist der einzige Weg zu
    /// einer Sitzung, ein `[Authorize]` dort waere ein Zirkelschluss. Jede weitere Seite,
    /// die hier landet, ist eine bewusste, im Code sichtbare Ausnahme - keine stillschweigend
    /// vergessene.
    ///
    /// Seit Plan 5 sind es vier. Die drei neuen liegen in Seiten/Oeffentlich, dessen
    /// _Imports.razor ausdruecklich KEIN `[Authorize]` traegt:
    ///
    /// - `PasswortVergessen` und `PasswortZuruecksetzen` - wer sein Passwort vergessen hat,
    ///   kann sich gerade nicht anmelden; hinter `[Authorize]` waeren beide unerreichbar.
    ///   Beide Endpunkte sind am Server ebenfalls [AllowAnonymous] und haben stattdessen
    ///   eine eigene Ratenbegrenzung.
    /// - `Zusage` - die Zu-/Absage ueber den Link aus der Erinnerungsmail. Mitglieder ohne
    ///   Benutzerkonto und Erziehungsberechtigte haben gar kein Konto und koennten sonst
    ///   nirgends antworten; das Geheimnis ist die UUID des Zusagesatzes, und der Server
    ///   gibt ueber sie nichts preis ausser diesem einen Termin (ZusageAntwortService).
    ///
    /// `Changelog` steht ABSICHTLICH nicht hier: Die Seite traegt [Authorize] ueber
    /// Seiten/Konto/_Imports.razor, wie die Vorlage sie hinter den AuthGuard des
    /// Kontobereichs stellt.
    private static readonly HashSet<string> OeffentlicheSeiten =
        ["Anmelden", "PasswortVergessen", "PasswortZuruecksetzen", "Zusage"];

    private static IEnumerable<Type> RoutbareSeiten() =>
        typeof(Fortissimo.Web.Seiten.Verwaltung.Protokoll).Assembly.GetTypes()
            .Where(t => t.GetCustomAttributes<RouteAttribute>().Any());

    /// Gegenprobe fuer den Test selbst: Bliebe die Menge leer, waeren die folgenden Tests
    /// immer gruen, ohne je etwas zu pruefen - dieselbe Absicherung wie in
    /// `VerwaltungAutorisierungTests.Es_gibt_mindestens_eine_routbare_Verwaltungsseite`.
    [Test]
    public void Es_gibt_mindestens_eine_routbare_Seite()
    {
        Assert.That(RoutbareSeiten(), Is.Not.Empty);
    }

    /// Die eigentliche Zusage. `GetCustomAttributes` (Mehrzahl), nicht `GetCustomAttribute`:
    /// administratorexklusive Verwaltungsseiten tragen zwei `[Authorize]` (Ordner-Attribut
    /// plus eigene Rollenangabe), die Einzahl-Ueberladung wirft dort `AmbiguousMatchException`
    /// (siehe VerwaltungAutorisierungTests).
    [Test]
    public void Jede_routbare_Seite_ausser_der_Ausnahmeliste_traegt_Authorize()
    {
        var ohneAttribut = RoutbareSeiten()
            .Where(t => !OeffentlicheSeiten.Contains(t.Name))
            .Where(t => !t.GetCustomAttributes<AuthorizeAttribute>().Any())
            .ToList();
        Assert.That(ohneAttribut, Is.Empty,
            "Seite(n) ohne [Authorize]: " + string.Join(", ", ohneAttribut.Select(t => t.Name)));
    }

    /// Die Gegenprobe zur Ausnahmeliste: Sie darf nicht stillschweigend alles durchlassen.
    /// Zwei Absicherungen - jeder Name muss zu genau einer tatsaechlich vorhandenen,
    /// tatsaechlich unbewachten Seite gehoeren (kein toter Eintrag, keine Seite, die die
    /// Liste faelschlich als oeffentlich behauptet, obwohl sie laengst [Authorize] traegt),
    /// und die Liste bleibt eine kleine Minderheit der routbaren Seiten - eine Liste, die
    /// zufaellig auf "alle Seiten" waechst, machte den Test oben leer und damit wirkungslos.
    [Test]
    public void Die_Ausnahmeliste_ist_klein_und_stimmt_mit_tatsaechlich_oeffentlichen_Seiten_ueberein()
    {
        var alle = RoutbareSeiten().ToList();
        var oeffentlich = alle.Where(t => OeffentlicheSeiten.Contains(t.Name)).ToList();

        Assert.That(oeffentlich, Has.Count.EqualTo(OeffentlicheSeiten.Count),
            "Jeder Name der Ausnahmeliste muss zu genau einer routbaren Seite gehoeren.");
        foreach (var seite in oeffentlich)
        {
            Assert.That(seite.GetCustomAttributes<AuthorizeAttribute>(), Is.Empty,
                $"{seite.Name} steht auf der Ausnahmeliste, traegt aber [Authorize] - von der Liste entfernen.");
        }
        Assert.That(OeffentlicheSeiten.Count, Is.LessThan(alle.Count),
            "Die Ausnahmeliste darf nicht auf die gesamte Seitenmenge anwachsen.");
    }
}
