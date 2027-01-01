using Fortissimo.Web.Tests.Bausteine;
using System.Reflection;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Web.Auth;
using Fortissimo.Web.Layout;
using Fortissimo.Web.Tests.Auth;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Layout;

/// Korrekturrunde 1 zu Aufgabe 4: `LadeZaehler` fing urspruenglich nur `ApiFehler` -
/// eine geworfene `HttpRequestException` (Netzwerkfehler, kein abgeschlossener
/// Fehlerstatus) lief daran vorbei und haette das ganze Layout umgerissen, weil es im
/// Projekt kein `<ErrorBoundary>` gibt.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class MitgliedLayoutTests : SeitenTestBasis
{
    private sealed class ErneuerungFake : ITokenErneuerung
    {
        public Task<bool> Erneuere() => Task.FromResult(false);
    }

    /// Registriert eine Api, die auf jede Anfrage mit einem Netzwerkfehler antwortet - das
    /// deckt beide Tests dieser Klasse: keiner von beiden braucht den Abzeichenzaehler
    /// tatsaechlich zu laden.
    private IRenderedComponent<MitgliedLayout> Gerendert(Role? rolle = null)
    {
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));
        Services.AddSingleton<AuthenticationStateProvider>(new RollenFake(rolle));
        var tokenSpeicher = new TokenSpeicher(new BrowserSpeicherFake());
        Services.AddSingleton(tokenSpeicher);
        Services.AddSingleton(new FortissimoAuthStateProvider(tokenSpeicher, new ErneuerungFake()));

        return Render<MitgliedLayout>(p => p
            .Add(l => l.Body, (RenderFragment)(b => b.AddMarkupContent(0, "<p>Inhalt</p>"))));
    }

    [Test]
    public void Uebersteht_einen_Netzwerkfehler_beim_Laden_des_Abzeichenzaehlers()
    {
        // Wirft die Ausnahme unbehandelt weiter, reisst dieser Aufruf um (bUnit meldet
        // eine waehrend des Renderns unbehandelte Ausnahme spaetestens hier).
        var cut = Gerendert();

        cut.WaitForAssertion(
            () => Assert.That(cut.FindAll(".fs-reiter"), Has.Count.EqualTo(5)),
            TimeSpan.FromSeconds(2));
    }

    /// WICHTIG 8 der Abschlusspruefung: Die untere Reiterleiste ist die Hauptnavigation der
    /// Anwendung und braucht dafuer ein <nav>-Element mit aria-label als Orientierungspunkt
    /// fuer Vorleseprogramme - vorher ein blosses <div>.
    [Test]
    public void Die_Reiterleiste_ist_ein_nav_mit_aria_label()
    {
        var cut = Gerendert();

        var nav = cut.Find("nav.fs-tableiste");
        Assert.That(nav.GetAttribute("aria-label"), Is.EqualTo("Hauptnavigation"));
    }

    /// Teilplan 4b, Punkt (d): Der fuenfte Reiter fuehrt aus dem Mitgliederbereich in die
    /// Verwaltung - aber nur fuer die beiden Rollen, die dort etwas zu suchen haben. Wer ihn
    /// nicht sehen darf, landete sonst ueber das Rollengate der VerwaltungsWache sofort
    /// wieder hier.
    [TestCase(Role.ADMINISTRATOR, 6)]
    [TestCase(Role.VERWALTUNG, 6)]
    [TestCase(Role.MITGLIED, 5)]
    [TestCase(Role.ZUSCHAUER, 5)]
    public void Den_Verwaltungsreiter_sehen_nur_die_beiden_Verwaltungsrollen(Role rolle, int erwartet)
    {
        var cut = Gerendert(rolle);

        cut.WaitForAssertion(() => Assert.That(cut.FindAll(".fs-reiter"), Has.Count.EqualTo(erwartet)));
        // Die Aufschrift ist seit dem 2026-09-19 gekuerzt ("Verw."), damit sechs Reiter auf ein
        // Telefon passen. Geprueft wird weiterhin die ZUSICHERUNG - wer den Reiter sieht -,
        // nicht die Schreibweise.
        Assert.That(cut.Markup.Contains("Verw."), Is.EqualTo(erwartet == 6));
    }

    /// Der Reiter zeigt auf MitgliedLayout.VerwaltungsEinstieg. Der Test prueft nicht die
    /// Zeichenkette, sondern dass es diese Route wirklich gibt: Das Ziel ist mit Teilplan 4c,
    /// Aufgabe 8 auf /mitglieder gewandert, und ein Tippfehler dort waere eine stille
    /// Sackgasse auf "Diese Seite gibt es nicht."
    [Test]
    public void Der_Verwaltungsreiter_zeigt_auf_eine_vorhandene_Route()
    {
        var routen = typeof(MitgliedLayout).Assembly.GetTypes()
            .SelectMany(t => t.GetCustomAttributes<RouteAttribute>())
            .Select(r => r.Template)
            .ToList();

        Assert.That(routen, Is.Not.Empty, "Ohne gefundene Routen prueft dieser Test nichts.");
        Assert.That(routen, Does.Contain(MitgliedLayout.VerwaltungsEinstieg));

        var cut = Gerendert(Role.VERWALTUNG);
        cut.WaitForAssertion(() => Assert.That(cut.FindAll(".fs-reiter"), Has.Count.EqualTo(6)));
        Assert.That(cut.FindAll("a.mud-nav-link").Select(a => a.GetAttribute("href")),
            Does.Contain(MitgliedLayout.VerwaltungsEinstieg));
    }

    /// Und der Wert selbst, nicht nur seine Existenz: Die Vorlage (MitgliedTabBar.tsx)
    /// fuehrt den Verwaltungsreiter auf die Mitgliederliste. `/instrumententypen` war der
    /// Notbehelf aus Teilplan 4b, solange es `/mitglieder` noch nicht gab; ein Rueckfall
    /// dorthin waere heute schlicht falsch, blieb aber still - der Test darueber prueft nur,
    /// dass das Ziel IRGENDEINE vorhandene Route ist, und /instrumententypen ist eine
    /// (Befund B3 der Modulpruefung). Deshalb steht die Adresse hier ausgeschrieben und
    /// nicht als MitgliedLayout.VerwaltungsEinstieg - sonst pruefte die Zusicherung die
    /// Konstante gegen sich selbst.
    [Test]
    public void Der_Verwaltungsreiter_fuehrt_auf_die_Mitgliederliste()
    {
        var cut = Gerendert(Role.VERWALTUNG);

        cut.WaitForAssertion(() => Assert.That(cut.FindAll(".fs-reiter"), Has.Count.EqualTo(6)));
        Assert.That(cut.FindAll("a.mud-nav-link").Select(a => a.GetAttribute("href")),
            Does.Contain("/mitglieder"));
    }

    /// **Regressionsschutz fuer einen Fehler, der stumm zuschlaegt.**
    ///
    /// Der Inhalt des Mitgliederbereichs muss unten Platz fuer die feste Reiterleiste
    /// lassen - sie liegt mit `position: fixed` darueber und nimmt ihm keinen Platz weg.
    /// Diesen Platz setzt `.fs-mein` in app.css. Damit die Regel ankommt, darf der
    /// Container **keine `pa-*`-Klasse** tragen: MudBlazors Abstandsklassen sind
    /// `!important` und ueberschreiben sie.
    ///
    /// Genau das war bis zum 2026-09-15 der Fall - `Class="pa-4"` plus ein
    /// `Style="padding-bottom: …"`, der vom ersten Tag an wirkungslos war. Im Browser
    /// gemessen kamen 16px an statt der noetigen 61: Auf dem Profil lag der
    /// Abmelden-Knopf unter der Leiste und war nicht mehr antippbar.
    ///
    /// Der Test prueft die KLASSEN, nicht die Darstellung - Letztere sieht bUnit nicht.
    /// Er faengt trotzdem den Rueckfall ab, denn der Fehler entsteht genau hier: jemand
    /// schreibt `pa-4` zurueck, und niemand merkt es, weil nichts bricht.
    [Test]
    public void Der_Inhalt_traegt_keine_Abstandsklasse_die_den_Platz_fuer_die_Leiste_frisst()
    {
        var cut = Gerendert();

        var inhalt = cut.Find(".fs-mein");
        var klassen = inhalt.GetAttribute("class")!.Split(' ');

        Assert.Multiple(() =>
        {
            Assert.That(klassen, Has.No.Member("pa-4"),
                "pa-4 ist padding: 16px !important und ueberschreibt die Polsterung aus .fs-mein.");
            Assert.That(klassen.Where(k => k.StartsWith("pa-") || k.StartsWith("pb-") || k.StartsWith("py-")),
                Is.Empty,
                "Keine Klasse darf den unteren Abstand setzen - der kommt aus .fs-mein in app.css.");
        });
    }

    /// Die Leiste ist die Hauptnavigation und braucht dafuer einen Orientierungspunkt -
    /// und `.fs-tableiste` ist zugleich der Haken, an dem die Hoehe in app.css haengt.
    [Test]
    public void Die_untere_Leiste_ist_als_Navigation_ausgezeichnet()
    {
        var cut = Gerendert();

        var leiste = cut.Find("nav.fs-tableiste");
        Assert.That(leiste.GetAttribute("aria-label"), Is.EqualTo("Hauptnavigation"));
    }

    /// Der Notenreiter steht JEDEM angemeldeten Mitglied offen (Nutzer am 2026-09-19: "alle
    /// Mitglieder benötigen lesenden Zugriff auf die Notendatenbank"). Anders als der
    /// Verwaltungsreiter hängt er an keiner Rolle.
    [TestCase(Role.MITGLIED)]
    [TestCase(Role.ZUSCHAUER)]
    [TestCase(Role.VERWALTUNG)]
    public void Den_Notenreiter_sieht_jede_Rolle(Role rolle)
    {
        var cut = Gerendert(rolle);

        cut.WaitForAssertion(() => Assert.That(cut.FindAll(".fs-reiter"), Is.Not.Empty));
        var ziele = cut.FindAll(".fs-reiter a").Select(a => a.GetAttribute("href"));
        Assert.That(ziele, Does.Contain("/mein/noten"));
    }
}
