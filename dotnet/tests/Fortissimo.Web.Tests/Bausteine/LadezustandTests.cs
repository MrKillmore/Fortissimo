using Bunit;
using Fortissimo.Web.Bausteine;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MudBlazor.Services;

namespace Fortissimo.Web.Tests.Bausteine;

/// WICHTIG 8 der Abschlusspruefung: Dieser Baustein steht auf jeder kuenftigen Seite - ohne
/// role="status"/aria-live waere weder ein Ladevorgang noch ein Ladefehler fuer ein
/// Vorleseprogramm bemerkbar. Vorher gab es fuer diesen Baustein ueberhaupt keinen Test.
public class LadezustandTests : BunitContext
{
    [SetUp]
    public void Setup()
    {
        // TryAdd, nicht Add: NUnit baut fuer diese Klasse EINE Instanz und ruft [SetUp] je
        // Test darauf auf. Beim zweiten Durchgang steht der Dienstbehaelter von bUnit schon
        // (der erste Test hat gerendert), und ein echtes Add wirft dann "New services ...
        // cannot be registered". MudBlazors AddMudServices faellt nicht auf, weil es selbst
        // durchgehend TryAdd verwendet.
        Services.TryAddScoped<Ladeanzeige>();
        Services.AddMudServices();
    }

    [Test]
    public void Traegt_role_status_waehrend_des_Ladens()
    {
        var cut = Render<Ladezustand>(p => p.Add(l => l.Laeuft, true));

        var wurzel = cut.Find("[role=status]");
        Assert.That(wurzel.GetAttribute("aria-live"), Is.EqualTo("polite"));
    }

    [Test]
    public void Traegt_role_alert_im_Fehlerzweig()
    {
        var cut = Render<Ladezustand>(p => p.Add(l => l.Fehler, "Die Daten konnten nicht geladen werden."));

        Assert.That(cut.Find("[role=alert]").TextContent, Does.Contain("Die Daten konnten nicht geladen werden."));
    }
}
