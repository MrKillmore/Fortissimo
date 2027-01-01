using Bunit;
using Fortissimo.Web.Seiten.Mein;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// Nur der Netzwerkfehler-Fall aus Korrekturrunde 1 - die eigentliche Darstellung
/// (Betreff, Zeitpunkt, TextMitLinks) ist bereits ueber `TextMitLinksTests` und
/// `AnzeigeTests` abgedeckt, ein voller Seiten-Testfall stand nicht im Auftrag.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class PostfachTests : SeitenTestBasis
{
    /// Ein Netzwerkfehler (keine abgeschlossene Antwort, also kein `ApiFehler`) darf die
    /// Seite nicht umreissen - Korrekturrunde 1: `Laden()` fing bislang nur `ApiFehler`,
    /// siehe `MitgliedLayoutTests` fuer denselben Fall in Aufgabe 4.
    [Test]
    public void Uebersteht_einen_Netzwerkfehler_beim_Laden()
    {
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));

        var cut = Render<Postfach>();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Die Daten konnten nicht geladen werden.")));
    }
}
