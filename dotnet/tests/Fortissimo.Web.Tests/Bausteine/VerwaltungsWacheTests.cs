using Bunit;
using Fortissimo.Shared;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Bausteine;

/// Das Gate hat vier Faelle, und alle vier sind verschieden: zwei Rollen duerfen, eine
/// darf nicht, und der Nichtangemeldete darf weder blockiert noch umgeleitet werden -
/// um den kuemmert sich [Authorize] auf der Seite.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class VerwaltungsWacheTests : SeitenTestBasis
{
    private IRenderedComponent<VerwaltungsWache> Gerendert(Role? rolle)
    {
        Services.AddSingleton<AuthenticationStateProvider>(new RollenFake(rolle));
        return Render<VerwaltungsWache>(p => p
            .Add(w => w.ChildContent, (RenderFragment)(b => b.AddMarkupContent(0, "<p id=\"inhalt\">Verwaltung</p>"))));
    }

    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    [Test]
    public void Verwaltung_sieht_den_Inhalt()
    {
        var cut = Gerendert(Role.VERWALTUNG);
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("#inhalt"), Has.Count.EqualTo(1)));
        Assert.That(Navigation.Uri, Does.Not.Contain("/mein/termine"));
    }

    [Test]
    public void Administrator_sieht_den_Inhalt()
    {
        var cut = Gerendert(Role.ADMINISTRATOR);
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("#inhalt"), Has.Count.EqualTo(1)));
    }

    [Test]
    public void Mitglied_landet_im_Mitgliederbereich_und_sieht_nichts()
    {
        var cut = Gerendert(Role.MITGLIED);
        cut.WaitForAssertion(() => Assert.That(Navigation.Uri, Does.EndWith("/mein/termine")));
        Assert.That(cut.FindAll("#inhalt"), Is.Empty);
    }

    /// Ein Nichtangemeldeter darf hier nicht haengenbleiben: Die Umleitung auf /anmelden
    /// entsteht im NotAuthorized-Zweig von Routes.razor, und der liegt im Rumpf dieses
    /// Layouts. Wer ihn blockte, naehme ihm die einzige Stelle, an der sie entsteht.
    [Test]
    public void Anonym_wird_durchgelassen_statt_umgeleitet()
    {
        var cut = Gerendert(null);
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("#inhalt"), Has.Count.EqualTo(1)));
        Assert.That(Navigation.Uri, Does.Not.Contain("/mein/termine"));
    }
}
