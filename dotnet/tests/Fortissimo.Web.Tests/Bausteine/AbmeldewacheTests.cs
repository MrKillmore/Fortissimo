using Bunit;
using Fortissimo.Web.Auth;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Bausteine;

/// Endet die Sitzung mitten im Betrieb, muss der Benutzer zur Anmeldung geführt werden.
///
/// Der `NotAuthorized`-Zweig in `Routes.razor` greift nur beim Laden einer Seite - eine
/// schon gerenderte bewertet `AuthorizeRouteView` nicht neu. Vor v3.1.9 blieb der Benutzer
/// deshalb auf einer Seite mit leeren Listen stehen; seit `Tokenwache` ein entwertetes
/// Token sofort abweist, ist das der Normalfall statt einer Seltenheit.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class AbmeldewacheTests : BunitContext
{
    private TokenSpeicher speicher = null!;
    private NavigationManager navigation = null!;

    [SetUp]
    public void Setup()
    {
        speicher = new TokenSpeicher(new BrowserSpeicherFake());
        Services.AddSingleton(speicher);
        navigation = Services.GetRequiredService<NavigationManager>();
    }

    private string Pfad => "/" + navigation.ToBaseRelativePath(navigation.Uri);

    /// Der Kern: Der Zugang fällt weg, die Wache führt zur Anmeldung.
    [Test]
    public void Faellt_der_Zugang_weg_geht_es_zur_Anmeldung()
    {
        navigation.NavigateTo("/mitglieder");
        Render<Abmeldewache>();

        speicher.SetzeZugang("irgendein.token.hier");   // angemeldet
        Assert.That(Pfad, Is.EqualTo("/mitglieder"), "Vorbedingung: eine Anmeldung schiebt niemanden weg");

        speicher.Leere().GetAwaiter().GetResult();      // Sitzung endet

        Assert.That(Pfad, Is.EqualTo("/anmelden"));
    }

    /// Eine Anmeldung ist ebenfalls eine Änderung am Speicher - sie darf niemanden
    /// wegschieben, sonst käme man nie über die Anmeldeseite hinaus.
    [Test]
    public void Eine_Anmeldung_leitet_nicht_um()
    {
        navigation.NavigateTo("/mitglieder");
        Render<Abmeldewache>();

        speicher.SetzeZugang("irgendein.token.hier");

        Assert.That(Pfad, Is.EqualTo("/mitglieder"));
    }

    /// Wer ohnehin auf einer Seite ohne Anmeldung steht, bleibt dort. Ein Gast, der über
    /// `/zusage/…` antwortet, hat nie ein Token - ihn zur Anmeldung zu schicken wäre eine
    /// Sackgasse, denn er hat kein Konto.
    [TestCase("/anmelden")]
    [TestCase("/passwort-vergessen")]
    [TestCase("/passwort-zuruecksetzen")]
    [TestCase("/zusage/abc-123")]
    public void Oeffentliche_Seiten_bleiben_stehen(string pfad)
    {
        navigation.NavigateTo(pfad);
        Render<Abmeldewache>();

        speicher.Leere().GetAwaiter().GetResult();

        Assert.That(Pfad, Is.EqualTo(pfad),
            "von einer Seite ohne Anmeldung darf niemand weggeschoben werden");
    }

    /// Nach dem Entfernen darf die Wache nicht weiterlaufen - sonst navigierte eine längst
    /// abgeräumte Komponente.
    [Test]
    public void Nach_dem_Abraeumen_wird_nicht_mehr_umgeleitet()
    {
        navigation.NavigateTo("/mitglieder");
        var cut = Render<Abmeldewache>();
        cut.Instance.Dispose();

        speicher.Leere().GetAwaiter().GetResult();

        Assert.That(Pfad, Is.EqualTo("/mitglieder"));
    }
}
