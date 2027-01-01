using System.Net;
using System.Text.Json;
using Bunit;
using Fortissimo.Web.Seiten.Oeffentlich;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fortissimo.Web.Tests.Seiten;

/// Das neue Passwort setzen - mit dem Token aus dem Link der Mail, ohne Anmeldung.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class PasswortZuruecksetzenTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public HttpStatusCode? Faellt { get; set; }

        /// Token und Passwort, wie sie tatsaechlich beim Server ankamen.
        public List<(string Token, string Passwort)> Gesendet { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var pfad = anfrage.RequestUri!.AbsolutePath;
            if (anfrage.Method != HttpMethod.Post || !pfad.EndsWith("auth/passwort-zuruecksetzen", StringComparison.Ordinal))
                throw new InvalidOperationException($"unerwartete Anfrage: {anfrage.Method} {pfad}");

            using var rumpf = JsonDocument.Parse(await anfrage.Content!.ReadAsStringAsync(ct));
            Gesendet.Add((rumpf.RootElement.GetProperty("token").GetString()!,
                rumpf.RootElement.GetProperty("neuesPasswort").GetString()!));

            if (Faellt is { } stand)
                return new HttpResponseMessage(stand)
                {
                    Content = new StringContent("{\"message\":\"Der Link ist ungültig oder abgelaufen\"}",
                        System.Text.Encoding.UTF8, "application/json"),
                };

            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }
    }

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    /// Der Token steht in der Abfragezeichenkette der Adresse, nicht im Formular - also
    /// muss der Test die Adresse setzen, bevor die Seite rendert.
    private IRenderedComponent<PasswortZuruecksetzen> Gerendert(string? token)
    {
        Services.GetRequiredService<NavigationManager>()
            .NavigateTo(token is null ? "/passwort-zuruecksetzen" : $"/passwort-zuruecksetzen?token={token}");
        return Render<PasswortZuruecksetzen>();
    }

    private static void Ausfuellen(IRenderedComponent<PasswortZuruecksetzen> cut, string neu, string wiederholung)
    {
        cut.FindAll("input[autocomplete=new-password]")[0].Change(neu);
        cut.FindAll("input[autocomplete=new-password]")[1].Change(wiederholung);
    }

    [Test]
    public void Zeigt_ohne_Token_kein_Formular_sondern_den_Weg_zu_einem_neuen_Link()
    {
        var cut = Gerendert(null);

        Assert.That(cut.FindAll("form"), Is.Empty, "Ohne Token gibt es nichts zu setzen.");
        Assert.That(cut.Markup, Does.Contain("Der Link ist unvollständig."));
        // role="status" am MudAlert, siehe Befund B-5.
        Assert.That(cut.Find("[role=status]").TextContent, Does.Contain("Der Link ist unvollständig."));
        Assert.That(cut.Find("a[href='/passwort-vergessen']").TextContent, Is.EqualTo("Neuen Link anfordern"));
    }

    [Test]
    public void Schickt_Token_und_neues_Passwort_und_fuehrt_zur_Anmeldung()
    {
        var cut = Gerendert("geheimer-token");

        Ausfuellen(cut, "EinLangesPasswort", "EinLangesPasswort");
        cut.Find("form").Submit();

        var navigation = Services.GetRequiredService<NavigationManager>();
        cut.WaitForState(() => navigation.Uri.EndsWith("/anmelden", StringComparison.Ordinal));
        Assert.That(handler.Gesendet, Is.EqualTo(new[] { ("geheimer-token", "EinLangesPasswort") }));
        Assert.That(Services.GetRequiredService<ISnackbar>().ShownSnackbars.Select(s => s.Message),
            Does.Contain("Passwort gesetzt — bitte melde dich neu an."));
    }

    [Test]
    public void Verhindert_das_Absenden_bei_abweichender_Wiederholung()
    {
        var cut = Gerendert("geheimer-token");

        Ausfuellen(cut, "EinLangesPasswort", "EinAnderesPasswort");
        cut.Find("form").Submit();

        Assert.That(handler.Gesendet, Is.Empty, "Der Server hätte gar nicht erst angefragt werden dürfen.");
        Assert.That(cut.Markup, Does.Contain("Die Passwörter stimmen nicht überein"));
    }

    [Test]
    public void Verhindert_das_Absenden_bei_zu_kurzem_Passwort()
    {
        var cut = Gerendert("geheimer-token");

        Ausfuellen(cut, "kurz", "kurz");
        cut.Find("form").Submit();

        Assert.That(handler.Gesendet, Is.Empty);
        Assert.That(cut.Markup, Does.Contain("mindestens zwölf Zeichen"));
    }

    /// Ein abgelaufener Token: Die Meldung des Servers steht da, es wird NICHT zur Anmeldung
    /// weitergeleitet, und der Weg zu einem neuen Link erscheint.
    [Test]
    public void Zeigt_die_Servermeldung_bei_einem_ungueltigen_Token()
    {
        handler.Faellt = HttpStatusCode.BadRequest;
        var cut = Gerendert("alter-token");

        Ausfuellen(cut, "EinLangesPasswort", "EinLangesPasswort");
        cut.Find("form").Submit();

        cut.WaitForState(() => cut.Markup.Contains("Der Link ist ungültig oder abgelaufen"));
        Assert.That(cut.Find("[role=alert]").TextContent, Does.Contain("Der Link ist ungültig oder abgelaufen"));
        Assert.That(Services.GetRequiredService<NavigationManager>().Uri, Does.Not.EndWith("/anmelden"));
        Assert.That(cut.FindAll("a[href='/passwort-vergessen']"), Has.Count.EqualTo(1));
        Assert.That(cut.FindAll("form"), Has.Count.EqualTo(1), "Ein zweiter Versuch muss möglich bleiben.");
    }

    /// Beide Bedingungen der Vorlage stehen DAUERHAFT am Formular, nicht erst nach einem
    /// Fehlschlag - und beide Felder tragen die Pflicht im DOM (Befunde B-3 und B-4).
    [Test]
    public void Nennt_beide_Passwortbedingungen_und_zeichnet_beide_Felder_als_Pflicht_aus()
    {
        var cut = Gerendert("geheimer-token");

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Mindestens zwölf Zeichen."));
            Assert.That(cut.Markup, Does.Contain("Muss mit dem Feld darüber übereinstimmen."));
            Assert.That(cut.FindAll("input[autocomplete=new-password]").Count(e => e.HasAttribute("required")),
                Is.EqualTo(2), "Beide Felder sind Pflicht, wie in der Vorlage.");
        });
    }
}
