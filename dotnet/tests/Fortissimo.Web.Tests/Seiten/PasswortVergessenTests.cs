using System.Net;
using System.Text.Json;
using Bunit;
using Fortissimo.Web.Seiten.Oeffentlich;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// Der Link zum Zuruecksetzen wird angefordert - ohne Anmeldung. Die Seite darf nicht
/// verraten, ob es ein Konto zu der Adresse gibt: Sie zeigt ausschliesslich die Meldung des
/// Servers, die fuer jede Adresse dieselbe ist.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class PasswortVergessenTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public const string Servermeldung = "Falls ein Konto zu dieser Adresse existiert, wurde eine E-Mail verschickt.";

        /// Wenn gesetzt, antwortet der Endpunkt mit diesem Stand statt mit der Meldung -
        /// 429 ist hier der wahrscheinliche Fall (der Endpunkt hat eine eigene
        /// Ratenbegrenzung).
        public HttpStatusCode? Faellt { get; set; }

        /// Die Adressen, die tatsaechlich beim Server ankamen - nur so laesst sich zeigen,
        /// dass der Knopf die EINGEGEBENE Adresse schickt und nicht irgendeine.
        public List<string> Adressen { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var pfad = anfrage.RequestUri!.AbsolutePath;
            // Pfad UND Methode: Ein Handler, der beides durchwinkt, liesse sich auf den
            // Anmelde-Endpunkt umbiegen, ohne dass ein Test rot wird.
            if (anfrage.Method != HttpMethod.Post || !pfad.EndsWith("auth/passwort-vergessen", StringComparison.Ordinal))
                throw new InvalidOperationException($"unerwartete Anfrage: {anfrage.Method} {pfad}");

            using var rumpf = JsonDocument.Parse(await anfrage.Content!.ReadAsStringAsync(ct));
            Adressen.Add(rumpf.RootElement.GetProperty("email").GetString()!);

            if (Faellt is { } stand)
                return new HttpResponseMessage(stand)
                {
                    Content = new StringContent("{\"message\":\"Zu viele Versuche. Bitte später erneut probieren.\"}",
                        System.Text.Encoding.UTF8, "application/json"),
                };

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent($"{{\"meldung\":\"{Servermeldung}\"}}",
                    System.Text.Encoding.UTF8, "application/json"),
            };
        }
    }

    /// Ein Handler, der die Antwort ANHAELT - ohne ihn waere der Zwischenzustand
    /// ("Wird gesendet …", gesperrter Knopf) unbeobachtbar, weil eine sofort fertige
    /// Antwort ihn im selben Rendervorgang wieder aufloest.
    private sealed class AnhaltenderHandler : HttpMessageHandler
    {
        public TaskCompletionSource<HttpResponseMessage> Antwort { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            // Dieselbe Pruefung wie im ApiHandler daneben: Ein Handler, der jede Anfrage mit
            // derselben angehaltenen Antwort bedient, ist auch dann gruen, wenn die Seite
            // einen ganz anderen Endpunkt oder eine andere Methode anspricht (Befund B-1 der
            // Pruefung zu Plan 5).
            var pfad = anfrage.RequestUri!.AbsolutePath;
            if (anfrage.Method != HttpMethod.Post || !pfad.EndsWith("auth/passwort-vergessen", StringComparison.Ordinal))
                throw new InvalidOperationException($"unerwartete Anfrage: {anfrage.Method} {pfad}");

            return Antwort.Task;
        }
    }

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    private static void Adresse(IRenderedComponent<PasswortVergessen> cut, string email) =>
        cut.Find("input[autocomplete=username]").Change(email);

    [Test]
    public void Schickt_die_eingegebene_Adresse_und_zeigt_die_Meldung_des_Servers()
    {
        var cut = Render<PasswortVergessen>();

        Adresse(cut, "hans@example.org");
        cut.Find("form").Submit();

        cut.WaitForState(() => cut.Markup.Contains(ApiHandler.Servermeldung));
        Assert.That(handler.Adressen, Is.EqualTo(new[] { "hans@example.org" }));
        // role="status" haengt als Komponentenattribut an MudAlert - dass es von dort
        // wirklich ins DOM durchschlaegt, sieht nur ein Test nach (Befund B-5).
        Assert.That(cut.Find("[role=status]").TextContent, Does.Contain(ApiHandler.Servermeldung));
        // Nach der Meldung ist das Formular weg: Ein zweiter Anlauf waere nur eine weitere
        // Mail, und die Vorlage raeumt es an dieser Stelle ebenfalls ab.
        Assert.That(cut.FindAll("form"), Is.Empty);
    }

    [Test]
    public void Fragt_ohne_Adresse_gar_nicht_erst_beim_Server_nach()
    {
        var cut = Render<PasswortVergessen>();

        cut.Find("form").Submit();

        Assert.That(handler.Adressen, Is.Empty, "Ein leeres Formular hätte nicht gesendet werden dürfen.");
        Assert.That(cut.Markup, Does.Contain("E-Mail-Adresse ist erforderlich"));
        // Die Pflicht steht auch im DOM, nicht nur in der Annotation - sonst sagt sie kein
        // Vorleseprogramm an (Befund B-4).
        Assert.That(cut.Find("input[autocomplete=username]").HasAttribute("required"), Is.True);
    }

    [Test]
    public void Fragt_bei_einer_unsinnigen_Adresse_gar_nicht_erst_beim_Server_nach()
    {
        var cut = Render<PasswortVergessen>();

        Adresse(cut, "kein-at-zeichen");
        cut.Find("form").Submit();

        Assert.That(handler.Adressen, Is.Empty);
        Assert.That(cut.Markup, Does.Contain("E-Mail-Adresse ist ungültig"));
    }

    /// Die Ratenbegrenzung ist der haeufige Fehlerfall - danach muss das Formular noch da
    /// sein. Die Vorlage schreibt Fehler und Erfolg in dieselbe Variable und laesst den
    /// Benutzer mit einer roten Zeile ohne Eingabefeld zurueck; hier bewusst anders.
    [Test]
    public void Laesst_das_Formular_nach_einem_Fehlschlag_stehen_und_zeigt_die_Servermeldung()
    {
        handler.Faellt = HttpStatusCode.TooManyRequests;
        var cut = Render<PasswortVergessen>();

        Adresse(cut, "hans@example.org");
        cut.Find("form").Submit();

        cut.WaitForState(() => cut.Markup.Contains("Zu viele Versuche"));
        // Der Fehlschlag als role="alert", nicht als "status": Er unterbricht (Befund B-5).
        Assert.That(cut.Find("[role=alert]").TextContent, Does.Contain("Zu viele Versuche"));
        Assert.That(cut.FindAll("form"), Has.Count.EqualTo(1), "Ein zweiter Versuch muss möglich bleiben.");
        Assert.That(cut.Markup, Does.Not.Contain(ApiHandler.Servermeldung));
    }

    [Test]
    public void Sperrt_den_Knopf_waehrend_gesendet_wird()
    {
        var anhaltend = new AnhaltenderHandler();
        Services.AddSingleton(ApiMit(anhaltend));
        var cut = Render<PasswortVergessen>();

        Adresse(cut, "hans@example.org");
        cut.Find("form").Submit();

        cut.WaitForState(() => cut.Find("button[type=submit]").HasAttribute("disabled"));
        Assert.That(cut.Find("button[type=submit]").TextContent, Does.Contain("Wird gesendet"));

        anhaltend.Antwort.SetResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"meldung\":\"Fertig.\"}", System.Text.Encoding.UTF8, "application/json"),
        });
        cut.WaitForState(() => cut.Markup.Contains("Fertig."));
    }
}
