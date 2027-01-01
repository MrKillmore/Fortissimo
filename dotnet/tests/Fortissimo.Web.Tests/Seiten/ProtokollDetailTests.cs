using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Protokoll;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// Der Detailtext ist in der Tabelle auf eine Zeile gekuerzt (fs-nowrap) und die Spalte
/// zudem vorgabeweise verborgen - ohne diesen Dialog waere ein Stapelabzug gar nicht
/// lesbar. Gegen den echten MudDialogProvider im selben Renderbaum, nicht gegen eine
/// Attrappe des DialogService: sonst pruefte der Test die Anzeige nicht, sondern ersetzte
/// sie. Muster aus ProfilTests.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class ProtokollDetailTests : SeitenTestBasis
{
    private sealed class ApiHandler(List<ProtokollEintragDto> eintraege) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(eintraege, options: JsonVertrag.Optionen),
            });
    }

    private static readonly ProtokollEintragDto Eintrag = new(
        7, new DateTime(2026, 9, 11, 8, 30, 0, DateTimeKind.Utc), ProtokollStufe.FEHLER, ProtokollBereich.MAIL,
        "Versand fehlgeschlagen", "SmtpException: connection refused", "admin@fortissimo.local");

    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Seite()
    {
        Services.AddSingleton(ApiMit(new ApiHandler([Eintrag])));
        return MitDialogen<Protokoll>();
    }

    [Test]
    public void Ein_Klick_auf_die_Zeile_zeigt_den_vollen_Detailtext()
    {
        var seite = Seite();
        seite.WaitForAssertion(() => Assert.That(seite.FindAll("tbody tr"), Has.Count.EqualTo(1)));

        seite.Find("tbody tr").Click();

        seite.WaitForAssertion(() => Assert.That(seite.FindAll("pre.fs-protokoll-details"), Has.Count.EqualTo(1)));
        Assert.That(seite.Find("pre.fs-protokoll-details").TextContent,
            Is.EqualTo("SmtpException: connection refused"));
    }

    /// Lehre 3 aus Plan 3: Der Titel geht ueber ShowAsync(titel, parameter) und wird von
    /// MudDialog selbst gerendert - ein eigenes TitleContent wuerde ihn verschlucken.
    [Test]
    public void Der_Dialogkopf_nennt_Stufe_und_Bereich_auf_Deutsch()
    {
        var seite = Seite();
        seite.WaitForAssertion(() => Assert.That(seite.FindAll("tbody tr"), Has.Count.EqualTo(1)));

        seite.Find("tbody tr").Click();

        seite.WaitForAssertion(() => Assert.That(seite.FindAll(".mud-dialog-title"), Has.Count.EqualTo(1)));
        Assert.That(seite.Find(".mud-dialog-title").TextContent.Trim(), Is.EqualTo("Fehler · E-Mail"));
    }
}
