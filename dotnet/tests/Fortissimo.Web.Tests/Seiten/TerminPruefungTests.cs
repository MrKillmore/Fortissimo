using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Termine;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// <summary>
/// Prüft die Liste nicht abgeschlossener Termine: Gründe, der Filter „Ohne Anwesenheit“ und der Sprung in die Terminbearbeitung.
/// </summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class TerminPruefungTests : SeitenTestBasis
{
    private sealed class ApiHandler(List<TerminPruefungDto> liste) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct) =>
            anfrage.RequestUri!.AbsolutePath.EndsWith("termine/pruefung")
                ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(liste, options: JsonVertrag.Optionen) })
                : throw new InvalidOperationException($"Unerwartete Anfrage im Test: {anfrage.RequestUri}");
    }

    private static readonly TerminPruefungDto StatusFalsch =
        new(1, "Umzug Nord", new DateTime(2026, 5, 1), TerminStatus.BESTAETIGT, true, false, false, false);

    private static readonly TerminPruefungDto OhneAnwesenheit =
        new(2, "Hochzeit Süd", new DateTime(2026, 6, 1), TerminStatus.DURCHGEFUEHRT, false, true, true, false);

    private void Liste(params TerminPruefungDto[] eintraege) => Services.AddSingleton(ApiMit(new ApiHandler([.. eintraege])));

    /// <summary>Jeder Termin nennt, was an ihm offen ist.</summary>
    [Test]
    public void Nennt_die_Gruende()
    {
        Liste(StatusFalsch, OhneAnwesenheit);

        var cut = MitDialogen<TerminPruefung>();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Umzug Nord"));
            Assert.That(cut.Markup, Does.Contain("Status nicht „durchgeführt“"));
            Assert.That(cut.Markup, Does.Contain("keine Anwesenheiten, Rechnung fehlt"));
        });
    }

    /// <summary>Der Filter „Ohne Anwesenheit“ zeigt nur Termine, bei denen Anwesenheiten fehlen.</summary>
    [Test]
    public void Der_Filter_zeigt_nur_Termine_ohne_Anwesenheit()
    {
        Liste(StatusFalsch, OhneAnwesenheit);
        var cut = MitDialogen<TerminPruefung>();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 2);

        cut.Find("button[data-wert=ohne-anwesenheit]").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1));
            Assert.That(cut.Markup, Does.Contain("Hochzeit Süd"));
            Assert.That(cut.Markup, Does.Not.Contain("Umzug Nord"));
        });
    }

    /// <summary>Ein Klick auf die Zeile springt in die Terminbearbeitung.</summary>
    [Test]
    public void Ein_Klick_oeffnet_den_Termin()
    {
        Liste(OhneAnwesenheit);
        var cut = MitDialogen<TerminPruefung>();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        cut.Find("tbody tr").Click();

        var navigation = Services.GetRequiredService<NavigationManager>();
        cut.WaitForAssertion(() => Assert.That(navigation.Uri, Does.EndWith("/termine/2/bearbeiten")));
    }

    /// <summary>Gibt es nichts zu prüfen, sagt die Seite das.</summary>
    [Test]
    public void Ohne_Auffaelligkeiten_steht_ein_Hinweis_da()
    {
        Liste();

        var cut = MitDialogen<TerminPruefung>();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("abgeschlossen")));
    }

    /// <summary>Der Knopf zum Abschließen erscheint erst mit einer Markierung.</summary>
    [Test]
    public void Der_Abschliessen_Knopf_erscheint_erst_mit_einer_Markierung()
    {
        Liste(StatusFalsch, OhneAnwesenheit);
        var cut = MitDialogen<TerminPruefung>();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 2);
        Assert.That(cut.FindAll("button.fs-sammel-abschliessen"), Is.Empty);

        var tabelle = cut.FindComponent<Tabelle<TerminPruefungDto>>();
        cut.InvokeAsync(() => tabelle.Instance.AuswahlChanged.InvokeAsync([StatusFalsch])).Wait();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.FindAll("button.fs-sammel-abschliessen"), Has.Count.EqualTo(1));
            Assert.That(cut.Find(".fs-auswahlzahl").TextContent.Trim(), Is.EqualTo("1 ausgewählt"));
        });
    }
}
