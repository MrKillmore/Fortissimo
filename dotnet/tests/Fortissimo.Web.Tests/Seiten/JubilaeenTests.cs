using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// <summary>
/// Prüft die Jubiläenliste: was sie zeigt und wohin ein Klick führt.
/// </summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class JubilaeenTests : SeitenTestBasis
{
    private sealed class ApiHandler(List<JubilaeumDto> liste) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct) =>
            anfrage.RequestUri!.AbsolutePath.EndsWith("/optionen")
                ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new Fortissimo.Shared.Optionen.OptionenDto([1, 15, 40]), options: JsonVertrag.Optionen) })
                : anfrage.RequestUri!.AbsolutePath.EndsWith("mitglieder/jubilaeen")
                ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(liste, options: JsonVertrag.Optionen) })
                : throw new InvalidOperationException($"Unerwartete Anfrage im Test: {anfrage.RequestUri}");
    }

    private void Liste(params JubilaeumDto[] eintraege) => Services.AddSingleton(ApiMit(new ApiHandler([.. eintraege])));

    /// <summary>Jedes Jubiläum erscheint mit Name, Jahren, Jahr und Eintrittsdatum.</summary>
    [Test]
    public void Zeigt_Name_Jubilaeum_Jahr_und_Eintritt()
    {
        Liste(new JubilaeumDto(7, "Anna", "Beispiel", new DateTime(2001, 3, 4), 2026, 25));

        var cut = MitDialogen<Jubilaeen>();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Beispiel, Anna"));
            Assert.That(cut.Markup, Does.Contain("25 Jahre"));
            Assert.That(cut.Markup, Does.Contain("04.03.2001"));
            Assert.That(cut.Markup, Does.Contain("2026"));
        });
    }

    /// <summary>Verifies that the subtitle names the configured years.</summary>
    [Test]
    public void Der_Untertitel_nennt_die_eingestellten_Jahre()
    {
        Liste();

        var cut = MitDialogen<Jubilaeen>();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("1, 15 und 40 Jahre im Verein")));
    }

    /// <summary>Gibt es keine Jubiläen, sagt die Seite das.</summary>
    [Test]
    public void Ohne_Jubilaeen_steht_ein_Hinweis_da()
    {
        Liste();

        var cut = MitDialogen<Jubilaeen>();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("keine Jubiläen")));
    }

    /// <summary>Ein Klick auf die Zeile öffnet das Mitglied.</summary>
    [Test]
    public void Ein_Klick_oeffnet_das_Mitglied()
    {
        Liste(new JubilaeumDto(7, "Anna", "Beispiel", new DateTime(2001, 3, 4), 2026, 25));
        var cut = MitDialogen<Jubilaeen>();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        cut.Find("tbody tr").Click();

        var navigation = Services.GetRequiredService<NavigationManager>();
        cut.WaitForAssertion(() => Assert.That(navigation.Uri, Does.EndWith("/mitglieder/7/bearbeiten")));
    }
}
