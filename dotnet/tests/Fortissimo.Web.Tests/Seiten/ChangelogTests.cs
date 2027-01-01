using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Version;
using Fortissimo.Shared;
using Fortissimo.Web.Layout;
using Fortissimo.Web.Seiten.Konto;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// "Was ist neu" - Nummer aus GET /version, Verlauf aus GET /version/changelog. Geprueft
/// wird je Abschnitt, welche Eintraege darunter stehen: Ein Vertauschen zweier Abschnitte
/// oder ein Sammelzweig, der alle Eintraege unter den ersten Abschnitt haengt, bliebe sonst
/// unbemerkt.
///
/// **Zwei Endpunkte seit dem 2026-09-18**: Der Verlauf verlangt eine Anmeldung, die Nummer
/// nicht. Der Handler unten beantwortet deshalb beide Pfade getrennt - und weist jeden
/// anderen ab, damit ein vertippter Pfad auffaellt statt still leer zu bleiben.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class ChangelogTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public VersionsInfo Info { get; set; } = new("1.4.2", "Musterverein");

        public ChangelogAbschnitt[] Verlauf { get; set; } =
        [
            new("1.4.2", "2026-09-11", ["Die Terminliste merkt sich das gewählte Jahr", "Zweiter Eintrag"]),
            new("1.3.0", "2026-08-30", ["Das Notenarchiv kennt Übungsmaterial"]),
        ];

        /// Wenn gesetzt, antwortet der Endpunkt mit diesem Stand statt mit `Info`.
        public HttpStatusCode? Faellt { get; set; }

        public List<string> Anfragen { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var pfad = anfrage.RequestUri!.AbsolutePath;
            Anfragen.Add(pfad);

            // Pfad UND Methode: Ein Handler, der nur den Pfad auswertet, ist ein halbes Loch -
            // `GetAsync("version")` zu `PostAsync("version", null)` umgebogen blieb gruen,
            // waehrend der echte Endpunkt mit 405 geantwortet haette (Befund B-1 der Pruefung
            // zu Plan 5, per Sabotage belegt). Vorbild: PasswortVergessenTests.ApiHandler.
            var verlauf = pfad.EndsWith("/version/changelog", StringComparison.Ordinal);
            if (anfrage.Method != HttpMethod.Get || !(verlauf || pfad.EndsWith("/version", StringComparison.Ordinal)))
                throw new InvalidOperationException($"unerwartete Anfrage: {anfrage.Method} {pfad}");

            if (Faellt is { } stand)
                return Task.FromResult(new HttpResponseMessage(stand)
                {
                    Content = new StringContent("{\"message\":\"Die Version ist nicht zu haben\"}",
                        System.Text.Encoding.UTF8, "application/json"),
                });

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = verlauf
                    ? JsonContent.Create(Verlauf, options: JsonVertrag.Optionen)
                    : JsonContent.Create(Info, options: JsonVertrag.Optionen),
            });
        }
    }

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
        // Der Rueckweg der Seite haengt an der Rolle - ohne Anmeldezustand liefe schon die
        // Einspritzung ins Leere. Die Testfaelle unten ueberschreiben diese Vorgabe.
        Rolle(Role.MITGLIED);
    }

    private void Rolle(Role rolle) => Services.AddSingleton<AuthenticationStateProvider>(new RollenFake(rolle));

    private IRenderedComponent<Changelog> Gerendert()
    {
        var cut = Render<Changelog>();
        cut.WaitForState(() => !cut.Markup.Contains("Wird geladen"));
        return cut;
    }

    [Test]
    public void Zeigt_die_installierte_Version_und_jeden_Abschnitt_mit_seinen_Eintraegen()
    {
        var cut = Gerendert();

        Assert.That(cut.Markup, Does.Contain("Installierte Version 1.4.2"));

        var abschnitte = cut.FindAll("section");
        Assert.That(abschnitte, Has.Count.EqualTo(2), "Zu jedem Abschnitt des Verlaufs gehört ein eigener Block.");

        Assert.Multiple(() =>
        {
            Assert.That(abschnitte[0].QuerySelector("h2")!.TextContent, Is.EqualTo("Version 1.4.2 · 11.09.2026"));
            Assert.That(abschnitte[0].QuerySelectorAll("li").Select(li => li.TextContent),
                Is.EqualTo(new[] { "Die Terminliste merkt sich das gewählte Jahr", "Zweiter Eintrag" }));
            Assert.That(abschnitte[1].QuerySelector("h2")!.TextContent, Is.EqualTo("Version 1.3.0 · 30.08.2026"));
            Assert.That(abschnitte[1].QuerySelectorAll("li").Select(li => li.TextContent),
                Is.EqualTo(new[] { "Das Notenarchiv kennt Übungsmaterial" }));
        });
    }

    /// Wie in der Vorlage: Was sich nicht als Datum lesen laesst, kommt unveraendert auf den
    /// Schirm, statt den Abschnitt zu verschlucken.
    [Test]
    public void Zeigt_ein_unlesbares_Datum_unveraendert()
    {
        handler.Verlauf = [new("2.0.0", "demnächst", ["Etwas Neues"])];

        var cut = Gerendert();

        Assert.That(cut.Find("section h2").TextContent, Is.EqualTo("Version 2.0.0 · demnächst"));
    }

    [Test]
    public void Zeigt_einen_Abschnitt_ohne_Datum_ohne_Trennzeichen()
    {
        handler.Verlauf = [new("2.0.0", null, ["Etwas Neues"])];

        var cut = Gerendert();

        Assert.That(cut.Find("section h2").TextContent, Is.EqualTo("Version 2.0.0"));
    }

    [Test]
    public void Sagt_es_wenn_noch_kein_Verlauf_hinterlegt_ist()
    {
        handler.Verlauf = [];

        var cut = Gerendert();

        Assert.That(cut.Markup, Does.Contain("Noch kein Verlauf hinterlegt."));
        Assert.That(cut.FindAll("section"), Is.Empty);
    }

    /// Die Meldung des Servers, nicht eine eigene - und kein halb gefuellter Verlauf
    /// daneben.
    [Test]
    public void Zeigt_die_Servermeldung_wenn_der_Verlauf_nicht_zu_laden_ist()
    {
        handler.Faellt = HttpStatusCode.InternalServerError;

        var cut = Gerendert();

        Assert.That(cut.Markup, Does.Contain("Die Version ist nicht zu haben"));
        Assert.That(cut.FindAll("section"), Is.Empty);
        Assert.That(cut.Markup, Does.Not.Contain("Installierte Version"));
    }

    /// Die Seite laeuft ohne Seitenleiste (Konto/_Imports.razor), der Link ist der einzige
    /// Weg zurueck. Fuer ein Mitglied fuehrt er ins Profil.
    [Test]
    public void Fuehrt_ein_Mitglied_ueber_den_Rueckweg_ins_Profil()
    {
        var cut = Gerendert();

        Assert.That(cut.Find("a[href='/mein/profil']").TextContent.Trim(), Is.EqualTo("Zurück zum Profil"));
    }

    /// Wer die Seite aus der Verwaltung aufruft, darf nicht im Mitgliederbereich landen -
    /// von dort fuehrt kein Weg zurueck in die Verwaltung ausser ueber einen weiteren Reiter.
    [TestCase(Role.VERWALTUNG)]
    [TestCase(Role.ADMINISTRATOR)]
    public void Fuehrt_die_Verwaltung_ueber_den_Rueckweg_in_die_Verwaltung(Role rolle)
    {
        Rolle(rolle);

        var cut = Gerendert();

        Assert.That(cut.FindAll("a[href='/mein/profil']"), Is.Empty);
        Assert.That(cut.Find($"a[href='{MitgliedLayout.VerwaltungsEinstieg}']").TextContent.Trim(),
            Is.EqualTo("Zurück zur Verwaltung"));
    }
}
