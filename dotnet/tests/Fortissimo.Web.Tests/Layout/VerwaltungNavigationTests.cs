using Fortissimo.Web.Tests.Bausteine;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Web.Auth;
using Fortissimo.Web.Layout;
using Fortissimo.Web.Tests.Auth;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Layout;

/// Die Gliederung ist die einzige Stelle, an der steht, welche Module es gibt - und die
/// adminOnly-Filterung ist der einzige Ort, an dem eine Verwaltungskraft von einem
/// Administrator unterschieden wird, bevor die API antwortet.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class VerwaltungNavigationTests : SeitenTestBasis
{
    private sealed class ErneuerungFake : ITokenErneuerung
    {
        public Task<bool> Erneuere() => Task.FromResult(false);
    }

    private TokenSpeicher speicher = null!;

    private IRenderedComponent<VerwaltungNavigation> Gerendert(Role rolle)
    {
        Services.AddSingleton<AuthenticationStateProvider>(new RollenFake(rolle));
        speicher = new TokenSpeicher(new BrowserSpeicherFake());
        Services.AddSingleton(speicher);
        Services.AddSingleton(new FortissimoAuthStateProvider(speicher, new ErneuerungFake()));
        return Render<VerwaltungNavigation>();
    }

    private static IEnumerable<string> Ziele(IRenderedComponent<VerwaltungNavigation> cut) =>
        cut.FindAll("a.mud-nav-link").Select(a => a.GetAttribute("href")!);

    /// Wie beim MitgliedLayout: ein <nav> mit aria-label als Orientierungspunkt fuer
    /// Vorleseprogramme, nicht ein blosses <div>.
    [Test]
    public void Die_Leiste_ist_ein_nav_mit_aria_label()
    {
        var cut = Gerendert(Role.VERWALTUNG);
        Assert.That(cut.Find("nav").GetAttribute("aria-label"), Is.EqualTo("Hauptnavigation"));
    }

    [Test]
    public void Verwaltung_sieht_die_Module_ohne_die_nur_fuer_Administratoren()
    {
        var cut = Gerendert(Role.VERWALTUNG);
        var ziele = Ziele(cut).ToList();

        Assert.That(ziele, Does.Contain("/mitglieder"));
        Assert.That(ziele, Does.Contain("/optionen"));
        Assert.That(ziele, Does.Not.Contain("/benutzer"));
        Assert.That(ziele, Does.Not.Contain("/protokoll"));
    }

    [Test]
    public void Administrator_sieht_Benutzer_und_Protokoll()
    {
        var cut = Gerendert(Role.ADMINISTRATOR);
        var ziele = Ziele(cut).ToList();

        Assert.That(ziele, Does.Contain("/benutzer"));
        Assert.That(ziele, Does.Contain("/protokoll"));
    }

    /// **Seit v4.0.6 ist "Termine" ein einzelner Punkt** (Nutzer am 2026-09-20): Terminarten
    /// sind zu den Stammdaten gewandert, Kunden sind ein eigener Hauptpunkt geworden. Bis
    /// dahin hingen beide als Unterpunkte am Termine-Zweig.
    [Test]
    public void Termine_ist_ein_einzelner_Punkt_ohne_Unterpunkte()
    {
        var cut = Gerendert(Role.VERWALTUNG);
        var ziele = Ziele(cut).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(ziele, Does.Contain("/termine"));
            Assert.That(ziele, Does.Contain("/kunden"), "Kunden ist ein Hauptpunkt");
            Assert.That(ziele, Does.Contain("/terminarten"), "Terminarten steht unter Stammdaten");
        });
    }

    /// Die Reihenfolge der Hauptpunkte ist eine Entscheidung des Nutzers, keine Laune der
    /// Liste - deshalb steht sie hier vollstaendig. Geprueft werden die Ziele in der
    /// Reihenfolge, in der sie in der Leiste stehen; die Unterpunkte der Zweige stehen
    /// dabei zwischen ihren Nachbarn.
    [Test]
    public void Die_Hauptpunkte_stehen_in_der_vom_Nutzer_gewuenschten_Reihenfolge()
    {
        var cut = Gerendert(Role.VERWALTUNG);
        var ziele = Ziele(cut).ToList();

        var erwartet = new[]
        {
            "/termine", "/mitglieder", "/probenreihen", "/kunden", "/musikstuecke",
            "/nachrichten", "/dateien",
            // Stammdaten: ein Zweig ohne eigenes Ziel, seine vier Eintraege in Folge
            "/stammdaten", "/instrumententypen", "/terminarten", "/ausruestungsgegenstaende",
            "/statistik",
        };
        Assert.That(ziele.Take(erwartet.Length), Is.EqualTo(erwartet));
    }

    /// "Schlüsseldaten" statt "Stammdaten" im Zweig: Der Zweig heisst schon so, und zwei
    /// gleiche Namen uebereinander sagen nicht, was sie unterscheidet (Nutzer am
    /// 2026-09-20). Geprueft wird der ANGEZEIGTE Text zum Ziel, nicht nur das Ziel.
    [Test]
    public void Der_Stammdatenzweig_nennt_den_eigenen_Punkt_Schluesseldaten()
    {
        var cut = Gerendert(Role.VERWALTUNG);

        var eintrag = cut.FindAll("a.mud-nav-link")
            .Single(a => a.GetAttribute("href") == "/stammdaten");
        Assert.Multiple(() =>
        {
            Assert.That(eintrag.TextContent.Trim(), Is.EqualTo("Schlüsseldaten"));
            Assert.That(cut.Markup, Does.Contain("Stammdaten"), "der Zweig selbst heisst weiterhin so");
        });
    }

    /// <summary>Verifies that the management role sees only the options in the admin group.</summary>
    [Test]
    public void Der_Admin_Zweig_zeigt_der_Verwaltung_nur_die_Optionen()
    {
        var cut = Gerendert(Role.VERWALTUNG);

        Assert.Multiple(() =>
        {
            Assert.That(Ziele(cut), Does.Contain("/optionen"));
            Assert.That(Ziele(cut), Does.Not.Contain("/benutzer"));
            Assert.That(Ziele(cut), Does.Not.Contain("/zeitplan"));
            Assert.That(Ziele(cut), Does.Not.Contain("/protokoll"));
            Assert.That(Ziele(cut), Does.Not.Contain("/vereinsdaten"));
        });
    }

    /// <summary>
    /// "Dateien" ist seit v3.1.16 EIN Punkt und fuehrt in den Dateibrowser (Nutzer am
    /// 2026-09-16). Bis dahin war es ein Klappzweig mit dem Hochladen als Hauptpunkt und
    /// dem Dateibrowser darunter - zwei Eintraege, deren Unterschied sich aus den Namen
    /// nicht erschloss.
    ///
    /// `/dokumente` darf nicht bloss verschwinden: Die Seite gibt es weiterhin, sie haengt
    /// jetzt am Hochladen-Knopf des Browsers. Dass sie aus der Navigation heraus ist, ist
    /// der Punkt dieses Tests.
    /// </summary>
    [Test]
    public void Dateien_ist_ein_Punkt_und_fuehrt_in_den_Dateibrowser()
    {
        var cut = Gerendert(Role.VERWALTUNG);
        var ziele = Ziele(cut).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(ziele, Does.Contain("/dateien"));
            Assert.That(ziele, Does.Not.Contain("/dokumente"));
        });
    }

    /// Der persoenliche Block am Fuss. **Profil und Post sind seit v4.0.6 dabei** (Nutzer
    /// am 2026-09-20): Beide gab es nur als Reiter im Mitgliederbereich, aus der Verwaltung
    /// heraus waren sie nur ueber den Umweg "Mein Bereich" zu erreichen.
    [Test]
    public void Der_persoenliche_Block_steht_am_Fuss()
    {
        var cut = Gerendert(Role.VERWALTUNG);
        var ziele = Ziele(cut).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(ziele, Does.Contain("/mein/termine"), "Mein Bereich");
            Assert.That(ziele, Does.Contain("/mein/profil"), "Profil");
            Assert.That(ziele, Does.Contain("/mein/nachrichten"), "Post");
            Assert.That(ziele, Does.Contain("/passwort-aendern"));
            Assert.That(ziele, Does.Contain("/changelog"));
        });
    }

    /// Und sie stehen UNTEN, hinter den Modulen - nicht zwischen ihnen. Der Trenner ist
    /// der Beleg dafuer, dass der Block ein eigener ist.
    [Test]
    public void Der_persoenliche_Block_steht_hinter_den_Modulen()
    {
        var cut = Gerendert(Role.VERWALTUNG);
        var ziele = Ziele(cut).ToList();

        Assert.That(ziele.IndexOf("/mein/profil"), Is.GreaterThan(ziele.IndexOf("/statistik")));
    }

    /// Lehre 4 aus Plan 3: ein anklickbares Element ohne Href muss ein echtes <button>
    /// sein, sonst ist es mit der Tastatur nicht erreichbar. Deshalb steht "Abmelden" als
    /// MudButton in der Leiste und nicht als MudNavLink ohne Href.
    [Test]
    public void Abmelden_ist_ein_echter_Knopf_und_leert_das_Zugangstoken()
    {
        var cut = Gerendert(Role.VERWALTUNG);
        speicher.SetzeZugang("irgendein.zugangs.token");

        var knopf = cut.FindAll("button").Single(b => b.TextContent.Contains("Abmelden"));
        knopf.Click();

        cut.WaitForAssertion(() => Assert.That(speicher.Zugang, Is.Null));
        Assert.That(Services.GetRequiredService<NavigationManager>().Uri, Does.EndWith("/anmelden"));
    }
}
