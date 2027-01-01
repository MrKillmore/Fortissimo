using Fortissimo.Web.Tests.Bausteine;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Web.Auth;
using Fortissimo.Web.Tests.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests;

/// WICHTIG 1 der Abschlusspruefung von Teilplan 4a. `VerwaltungAutorisierungTests` haelt die
/// strukturelle Seite der Zusage fest (jede Seite traegt [Authorize]); dieser Test prueft
/// die andere Haelfte - dass die Verdrahtung tatsaechlich greift, ueber die volle Kette
/// App -&gt; Routes -&gt; AuthorizeRouteView -&gt; [Authorize] (aus Seiten/Verwaltung/_Imports.razor)
/// -&gt; Routes.razor NotAuthorized -&gt; Umleitung, nicht nur ueber Reflexion.
///
/// Gegenprobe (von Hand, siehe Abschlussfixbericht): Mit "@attribute [Authorize]" aus
/// Seiten/Verwaltung/_Imports.razor entfernt, wird dieser Test rot - Protokoll faengt dann
/// an zu laden statt auf /anmelden umzuleiten, und die WaitForAssertion laeuft in ihren
/// Timeout.
///
/// Aufgabe 9, Korrekturrunde 1: `Gerendert` und die Nichtangemeldet-Variante nehmen seither
/// die Route als Parameter und laufen zusaetzlich gegen `/benutzer` - die zweite
/// administratorexklusive Seite war bis dahin nur strukturell abgedeckt
/// (`VerwaltungAutorisierungTests`), der End-zu-Ende-Erfolgsfall stand nur im Aufgabenbericht
/// (siehe dortiger Fixbericht). Die urspruenglichen `/protokoll`-Faelle blieben dabei in
/// Aussage und Pruefung unveraendert - nur ihr Aufruf traegt jetzt die Route explizit mit.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class RoutesTests : SeitenTestBasis
{
    private sealed class ErneuerungFake : ITokenErneuerung
    {
        public Task<bool> Erneuere() => Task.FromResult(false);
    }

    // bUnits eigener Authorization-Testdoppelgaenger: AuthorizeRouteView verlangt einen
    // echten IAuthorizationService, den bUnit ohne diesen Aufruf verweigert
    // (MissingBunitAuthorizationException). SetNotAuthorized bildet exakt den
    // Nichtangemeldeten ab, den VerwaltungsWache absichtlich durchlaesst - siehe deren
    // Kommentar: Um ihn kuemmert sich [Authorize] auf der Seite.
    private IRenderedComponent<App> OhneAnmeldungGerendert(string route)
    {
        AddAuthorization().SetNotAuthorized();

        // PasswortWache und VerwaltungNavigation injizieren die konkrete Klasse (nicht nur
        // die Basisklasse) - ohne Registrierung schluege das Rendern von OeffentlichLayout
        // (im NotAuthorized-Zweig) an dieser Stelle fehl, unabhaengig vom eigentlichen Test.
        var tokenSpeicher = new TokenSpeicher(new BrowserSpeicherFake());
        Services.AddSingleton(tokenSpeicher);
        Services.AddSingleton(new FortissimoAuthStateProvider(tokenSpeicher, new ErneuerungFake()));
        // Nur damit Anmelden.razor.cs (Api injiziert, aber im Ruhezustand nichts aufruft)
        // sich ueberhaupt konstruieren laesst, sobald die Umleitung dort ankommt.
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));

        Services.GetRequiredService<NavigationManager>().NavigateTo(route);
        return Render<App>();
    }

    [Test]
    public void Protokoll_leitet_ohne_Anmeldung_auf_Anmelden_um()
    {
        var cut = OhneAnmeldungGerendert("/protokoll");
        var navigation = Services.GetRequiredService<NavigationManager>();

        cut.WaitForAssertion(() => Assert.That(navigation.Uri, Does.EndWith("/anmelden")));
        Assert.That(cut.Markup, Does.Not.Contain("Jetzt bereinigen"),
            "Die Protokollseite haette ohne Anmeldung gar nicht erst rendern duerfen.");
    }

    /// Aufgabe 9, Korrekturrunde 1: derselbe Fall fuer `/benutzer` - bislang unbelegt fuer
    /// diese Seite, siehe Klassenkommentar.
    [Test]
    public void Benutzer_leitet_ohne_Anmeldung_auf_Anmelden_um()
    {
        var cut = OhneAnmeldungGerendert("/benutzer");
        var navigation = Services.GetRequiredService<NavigationManager>();

        cut.WaitForAssertion(() => Assert.That(navigation.Uri, Does.EndWith("/anmelden")));
        Assert.That(cut.Markup, Does.Not.Contain("Neuer Benutzer"),
            "Die Benutzerseite haette ohne Anmeldung gar nicht erst rendern duerfen.");
    }

    /// Registriert einen ECHTEN IAuthorizationService statt bUnits eigenem
    /// AddAuthorization()-Testdoppel. Grund (nachgestellt und im Aufgabenbericht zu dieser
    /// Aufgabe belegt): `BunitAuthorizationService.AuthorizeAsync` entscheidet nur zwei
    /// reine Faelle richtig - eine Anforderungsliste, die ausschliesslich aus
    /// `DenyAnonymousAuthorizationRequirement` besteht, oder eine, die ausschliesslich aus
    /// `RolesAuthorizationRequirement` besteht. Protokoll (und seit Aufgabe 9 auch Benutzer)
    /// traegt BEIDE Anforderungsarten gleichzeitig (zentrales [Authorize] + eigenes
    /// [Authorize(Roles=...)]); diese GEMISCHTE Liste liefert beim Testdoppel immer
    /// `Failed()`, unabhaengig von der tatsaechlichen Rolle - ein Test darueber koennte also
    /// nie den Erfolgsfall zeigen, und selbst der Fehlschlagsfall waere nicht wirklich
    /// rollensensitiv (er bliebe gruen, auch wenn die Rollenangabe vertauscht wuerde).
    /// `AddAuthorizationCore()` registriert `IAuthorizationService` nur per `TryAdd` - der
    /// von bUnit beim Kontextaufbau per einfachem `AddSingleton` vorregistrierte Platzhalter
    /// bliebe also aktiv; die explizite Ueberschreibung mit `DefaultAuthorizationService`
    /// danach ist noetig, sonst greift weiter der Platzhalter.
    private IRenderedComponent<App> Gerendert(Role rolle, string route)
    {
        Services.AddAuthorizationCore();
        Services.AddSingleton<IAuthorizationService, DefaultAuthorizationService>();
        // RollenFake treibt die tatsaechliche kaskadierte Anmeldung (App.razor:
        // <CascadingAuthenticationState>), gegen die AuthorizeRouteView prueft.
        Services.AddSingleton<AuthenticationStateProvider>(new RollenFake(rolle));

        // PasswortWache (OeffentlichLayout, Faelle ohne Rolle) und VerwaltungNavigation
        // (VerwaltungLayout, Erfolgsfall) injizieren die konkrete Klasse, nicht nur die
        // Basisklasse - ohne Registrierung schluege ihre Konstruktion fehl, unabhaengig vom
        // eigentlichen Test. Bewusst eine eigene, von RollenFake losgeloeste Instanz (wie
        // im bisherigen Bestand): Beide Komponenten nutzen sie nur fuer sich selbst
        // (Passwortzwang bzw. Admin-Sichtbarkeit der Seitenleiste), nicht fuer die
        // Autorisierungsentscheidung dieses Tests.
        var tokenSpeicher = new TokenSpeicher(new BrowserSpeicherFake());
        Services.AddSingleton(tokenSpeicher);
        Services.AddSingleton(new FortissimoAuthStateProvider(tokenSpeicher, new ErneuerungFake()));

        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));
        // Erst im Erfolgsfall noetig, wo die Seite tatsaechlich rendert (Muster aus
        // ProtokollBereinigenTests) - im Misserfolgsfall unschaedlich, weil ungenutzt.

        Services.GetRequiredService<NavigationManager>().NavigateTo(route);
        return Render<App>();
    }

    /// Teilplan 4b, Punkt (c): Angemeldet, aber ohne die verlangte Rolle. Bis 4a fuehrte auch
    /// dieser Fall auf /anmelden - fuer jemanden, der angemeldet ist, eine Sackgasse. Der
    /// Test prueft beide Haelften: die Meldung erscheint UND es wird nicht umgeleitet.
    [Test]
    public void Protokoll_zeigt_der_falschen_Rolle_die_Berechtigungsmeldung()
    {
        var cut = Gerendert(Role.VERWALTUNG, "/protokoll");
        var navigation = Services.GetRequiredService<NavigationManager>();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Keine Berechtigung")));
        Assert.That(navigation.Uri, Does.Not.EndWith("/anmelden"),
            "Eine angemeldete Verwaltungskraft darf nicht auf die Anmeldeseite geworfen werden.");
        Assert.That(cut.Markup, Does.Not.Contain("Jetzt bereinigen"));
    }

    /// Der dritte Zustand, der bis zu dieser Nachbesserung durch keinen Test bewiesen war:
    /// angemeldet MIT der verlangten Rolle. Ohne diesen Test wuerde ein Fehler, der
    /// Administratoren komplett aussperrt (etwa ein Tippfehler in der Rollenangabe), erst
    /// bei der Handpruefung in Aufgabe 11 auffallen - und bis dahin waeren fuenf weitere
    /// Seiten auf demselben Muster gebaut.
    [Test]
    public void Protokoll_ist_fuer_Administratoren_erreichbar()
    {
        var cut = Gerendert(Role.ADMINISTRATOR, "/protokoll");
        var navigation = Services.GetRequiredService<NavigationManager>();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Jetzt bereinigen")));
        Assert.That(cut.Markup, Does.Not.Contain("Keine Berechtigung"));
        Assert.That(navigation.Uri, Does.Not.EndWith("/anmelden"));
    }

    /// Aufgabe 9, Korrekturrunde 1: derselbe Fehlschlagsfall fuer `/benutzer` - eine
    /// administratorexklusive Kontenseite, bei der "schmales Restrisiko" der falsche Massstab
    /// ist (siehe Befund). Marker ist "Neuer Benutzer" statt "Jetzt bereinigen".
    [Test]
    public void Benutzer_zeigt_der_falschen_Rolle_die_Berechtigungsmeldung()
    {
        var cut = Gerendert(Role.VERWALTUNG, "/benutzer");
        var navigation = Services.GetRequiredService<NavigationManager>();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Keine Berechtigung")));
        Assert.That(navigation.Uri, Does.Not.EndWith("/anmelden"),
            "Eine angemeldete Verwaltungskraft darf nicht auf die Anmeldeseite geworfen werden.");
        Assert.That(cut.Markup, Does.Not.Contain("Neuer Benutzer"));
    }

    /// Aufgabe 9, Korrekturrunde 1: der Erfolgsfall fuer `/benutzer`, bislang nur in einer
    /// verworfenen, nicht committeten Sonde gezeigt (siehe Fixbericht zu Aufgabe 9) - jetzt
    /// derselbe End-zu-Ende-Nachweis wie fuer Protokoll, nicht nur die strukturelle Zusage aus
    /// `VerwaltungAutorisierungTests`.
    [Test]
    public void Benutzer_ist_fuer_Administratoren_erreichbar()
    {
        var cut = Gerendert(Role.ADMINISTRATOR, "/benutzer");
        var navigation = Services.GetRequiredService<NavigationManager>();

        // Nicht mehr am Anlegen-Knopf festgemacht: Der steht seit Befund B-06 in der
        // Werkzeugleiste der Tabelle und damit nur, wenn die Liste geladen ist. Ob die
        // Route erreichbar ist, zeigt die Ueberschrift der Seite genauso.
        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Zugänge zur Anwendung")));
        Assert.That(cut.Markup, Does.Not.Contain("Keine Berechtigung"));
        Assert.That(navigation.Uri, Does.Not.EndWith("/anmelden"));
    }

    /// Plan 5: Der Aenderungsverlauf steht wie in der Vorlage hinter der Anmeldung - das
    /// Attribut sitzt in Seiten/Konto/_Imports.razor, nicht an der Seite. Waere es dort
    /// verloren, faellt es hier auf und nicht erst im Betrieb.
    [Test]
    public void Changelog_leitet_ohne_Anmeldung_auf_Anmelden_um()
    {
        var cut = OhneAnmeldungGerendert("/changelog");
        var navigation = Services.GetRequiredService<NavigationManager>();

        cut.WaitForAssertion(() => Assert.That(navigation.Uri, Does.EndWith("/anmelden")));
        Assert.That(cut.Markup, Does.Not.Contain("Was ist neu"));
    }

    /// Die Gegenrichtung, und der eigentliche Zweck von Seiten/Oeffentlich: Die Zu-/Absage
    /// aus der Erinnerungsmail muss OHNE Anmeldung aufgehen - sonst koennten Mitglieder ohne
    /// Benutzerkonto und Erziehungsberechtigte gar nicht antworten. Ein versehentliches
    /// `[Authorize]` in Seiten/Oeffentlich/_Imports.razor wuerde die Seite still auf die
    /// Anmeldung umleiten; genau das schliesst dieser Test aus. Die Api antwortet hier mit
    /// einem Verbindungsabbruch - dass die Seite ihre Ersatzmeldung zeigt, beweist, dass sie
    /// ueberhaupt gerendert hat.
    [Test]
    public void Zusage_ist_ohne_Anmeldung_erreichbar()
    {
        var cut = OhneAnmeldungGerendert("/zusage/11111111-2222-3333-4444-555555555555");
        var navigation = Services.GetRequiredService<NavigationManager>();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Dieser Link ist ungültig")));
        Assert.That(navigation.Uri, Does.Not.EndWith("/anmelden"));
    }
}
