using System.Reflection;
using Fortissimo.Web.Layout;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Tests.Seiten;

/// WICHTIG 1 der Abschlusspruefung von Teilplan 4a: `[Authorize]` sitzt seither einmal in
/// Seiten/Verwaltung/_Imports.razor statt an jeder einzelnen Seite - eine kuenftige Seite,
/// die das Attribut vergisst, waere sonst ein stilles Sicherheitsloch (siehe die
/// Begruendung dort und VerwaltungsWache.razor.cs). Dieser Test haelt die Zusage
/// strukturell fest, nicht nur fuer Protokoll: Er laeuft ueber jede routbare Komponente
/// unterhalb von Fortissimo.Web.Seiten.Verwaltung **und seiner Unterordner** und verlangt
/// fuer jede sowohl `AuthorizeAttribute` als auch `LayoutAttribute ==
/// typeof(VerwaltungLayout)`.
public class VerwaltungAutorisierungTests
{
    private const string Wurzel = "Fortissimo.Web.Seiten.Verwaltung";

    /// Nachpruefungsbefund: `t.Namespace == Wurzel` (exakte Gleichheit) verlor lautlos jede
    /// Seite in einem Unterordner (z. B. Seiten/Verwaltung/Mitglieder/, Namensraum
    /// "...Verwaltung.Mitglieder") - die Leer-Mengen-Absicherung unten faengt das nicht,
    /// weil Protokoll allein die Menge schon nicht-leer haelt. Reiner StartsWith waere die
    /// falsche Abhilfe gewesen: Er finge auch einen Namensraum wie
    /// "...Seiten.VerwaltungFremd" ein - die Grenze ist der Punkt, nicht das blosse Praefix.
    /// Eigene Funktion statt Inline-Lambda, damit die Grenzfaelle unten ohne einen echten
    /// Unterordner-Typ pruefbar sind.
    internal static bool ImVerwaltungsNamensraum(string? namensraum) =>
        namensraum == Wurzel || (namensraum is not null && namensraum.StartsWith(Wurzel + ".", StringComparison.Ordinal));

    [TestCase(Wurzel, ExpectedResult = true, TestName = "Der Ordner selbst gehoert dazu")]
    [TestCase(Wurzel + ".Mitglieder", ExpectedResult = true, TestName = "Ein Unterordner gehoert dazu")]
    [TestCase(Wurzel + ".Mitglieder.Dialoge", ExpectedResult = true, TestName = "Ein tieferer Unterordner gehoert dazu")]
    [TestCase("Fortissimo.Web.Seiten.VerwaltungFremd", ExpectedResult = false, TestName = "Ein Praefix-Nachbar ohne Punkt gehoert nicht dazu")]
    [TestCase("Fortissimo.Web.Seiten.Mein", ExpectedResult = false, TestName = "Ein fremder Namensraum gehoert nicht dazu")]
    [TestCase(null, ExpectedResult = false, TestName = "Kein Namensraum gehoert nicht dazu")]
    public bool ImVerwaltungsNamensraum_grenzt_richtig_ab(string? namensraum) => ImVerwaltungsNamensraum(namensraum);

    private static IEnumerable<Type> VerwaltungsSeiten() =>
        typeof(Fortissimo.Web.Seiten.Verwaltung.Protokoll).Assembly.GetTypes()
            .Where(t => ImVerwaltungsNamensraum(t.Namespace) && t.GetCustomAttributes<RouteAttribute>().Any());

    /// Gegenprobe fuer den Test selbst, nicht fuer das Geruest: Bliebe die Menge leer (ein
    /// falsch gebildeter Namensraumfilter etwa), waeren die beiden folgenden Tests immer
    /// gruen, ohne je etwas zu pruefen - genau die Fehlersorte, die diese Planreihe schon
    /// zweimal eingefangen hat. Deckt aber NICHT den Unterordner-Fall ab (Protokoll allein
    /// haelt die Menge schon nicht-leer) - dafuer die Grenzfall-Tests oben.
    [Test]
    public void Es_gibt_mindestens_eine_routbare_Verwaltungsseite()
    {
        Assert.That(VerwaltungsSeiten(), Is.Not.Empty);
    }

    /// `GetCustomAttributes` (Mehrzahl), nicht `GetCustomAttribute`: Seit Teilplan 4b tragen
    /// die administratorexklusiven Seiten ein zweites `[Authorize(Roles = ...)]` zusaetzlich
    /// zu dem aus _Imports.razor. `AuthorizeAttribute` erlaubt das (AllowMultiple), aber die
    /// Einzahl-Ueberladung wirft dann `AmbiguousMatchException` - der Test waere rot, obwohl
    /// die Seite besser geschuetzt ist als zuvor. Nachgestellt und gesehen.
    [Test]
    public void Jede_Verwaltungsseite_traegt_Authorize()
    {
        var ohneAttribut = VerwaltungsSeiten().Where(t => !t.GetCustomAttributes<AuthorizeAttribute>().Any()).ToList();
        Assert.That(ohneAttribut, Is.Empty,
            "Seite(n) ohne [Authorize]: " + string.Join(", ", ohneAttribut.Select(t => t.Name)));
    }

    [Test]
    public void Jede_Verwaltungsseite_traegt_das_VerwaltungLayout()
    {
        var ohneLayout = VerwaltungsSeiten()
            .Where(t => t.GetCustomAttribute<LayoutAttribute>()?.LayoutType != typeof(VerwaltungLayout))
            .ToList();
        Assert.That(ohneLayout, Is.Empty,
            "Seite(n) ohne VerwaltungLayout: " + string.Join(", ", ohneLayout.Select(t => t.Name)));
    }

    /// Die administratorexklusiven Seiten tragen ihre Rolle selbst - moeglich erst seit dem
    /// NotAuthorized-Zweig in Routes.razor (Teilplan 4b, Aufgabe 3). Der Test nennt die
    /// Seiten beim Namen statt eine Regel zu raten, und die Gegenprobe steckt in der
    /// Gleichheit: Traegt eine weitere Seite eine Rollenangabe, faellt der Test um - eine,
    /// die Verwaltungskraefte aussperrt, ohne dass es jemandem auffiele.
    [Test]
    public void Nur_Protokoll_Benutzer_und_Zeitplan_verlangen_die_Administratorrolle()
    {
        var mitRolle = VerwaltungsSeiten()
            .Where(t => t.GetCustomAttributes<AuthorizeAttribute>().Any(a => a.Roles is not null))
            .Select(t => t.Name)
            .OrderBy(n => n)
            .ToList();

        Assert.That(mitRolle, Is.EqualTo(new[] { "Benutzer", "Protokoll", "Zeitplan", "ZeitplanBearbeiten" }));

        foreach (var seite in VerwaltungsSeiten().Where(t => mitRolle.Contains(t.Name)))
        {
            Assert.That(seite.GetCustomAttributes<AuthorizeAttribute>().Select(a => a.Roles),
                Does.Contain(nameof(Fortissimo.Shared.Role.ADMINISTRATOR)),
                $"{seite.Name} verlangt eine Rolle, aber nicht die des Administrators.");
        }
    }
}
