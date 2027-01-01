using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Kunden;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fortissimo.Web.Tests.Seiten;

/// Befund B1 der Nachpruefung von 4c: Der gesamte Anlege-Pfad des Kunden war ungeprueft.
/// Die dreifache Sabotage `Name = "SABOTAGE"` im POST-Rumpf, `Rueckmeldung.Erfolg("XXX")`
/// und `Navigation.NavigateTo("/SABOTAGE")` liess 319 von 319 Tests gruen. Wortgleich
/// derselbe Befund, den dieselbe Nachpruefung fuer das Musikstueck schon gefunden hatte
/// (siehe Klassenkommentar von MusikstueckNeuTests) - fuer den Kunden war die Lehre nicht
/// mitgezogen worden. Diese Klasse deckt dieselben drei Stuecke ab: abgeschickte Nutzdaten,
/// Sprungziel und Erfolgsmeldung.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class KundeNeuTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<(HttpMethod V, string A, string R)> Anfragen { get; } = [];

        /// Die Id, die der Server dem neuen Datensatz gibt - das Sprungziel muss genau diese
        /// tragen, nicht etwa die des ersten Listeneintrags.
        public int NeueId { get; set; } = 77;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var rumpf = anfrage.Content is null ? "" : await anfrage.Content.ReadAsStringAsync(ct);
            Anfragen.Add((anfrage.Method, anfrage.RequestUri!.PathAndQuery, rumpf));

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(
                    new KundeDto(NeueId, null, "Buergerverein Nord", KundeStatus.ERSTANFRAGE, "Frau Dahlke",
                        null, null, "Delmenhorst", null, null, null, null, null, null, null, null, null,
                        new DateTime(2026, 3, 1, 8, 0, 0, DateTimeKind.Utc)),
                    options: JsonVertrag.Optionen),
            };
        }
    }

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Seite() => MitDialogen<KundeNeu>();

    /// Ohne Umlaute in den Testdaten: JsonVertrag escapt alles ausserhalb von ASCII
    /// ("Schützenverein"), ein Does.Contain auf einen Umlaut im Rumpf traefe nie.
    [Test]
    public void Legt_den_Kunden_mit_den_eingegebenen_Werten_an()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-kunde").Count == 1);

        cut.Find("input[name=name]").Change("Buergerverein Nord");
        cut.Find("input[name=ansprechpartner]").Change("Frau Dahlke");
        cut.Find("input[name=ort]").Change("Delmenhorst");

        cut.WaitForState(() => !cut.Find("form.fs-kunde button[type=submit]").HasAttribute("disabled"));
        cut.Find("form.fs-kunde").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Post));
        var post = handler.Anfragen.Last(a => a.V == HttpMethod.Post);
        Assert.Multiple(() =>
        {
            Assert.That(post.A, Is.EqualTo("/api/kunden"));
            Assert.That(post.R, Does.Contain("\"name\":\"Buergerverein Nord\""));
            Assert.That(post.R, Does.Contain("\"ansprechpartner\":\"Frau Dahlke\""));
            Assert.That(post.R, Does.Contain("\"ort\":\"Delmenhorst\""));
            // FeldEingabe.Leer: ein nicht ausgefuelltes Feld geht als null hinaus, nicht als
            // leere Zeichenkette - der Server legte "" sonst als erfassten Wert ab.
            Assert.That(post.R, Does.Contain("\"telefon\":null"));
        });
    }

    /// Der Knopf heisst "Anlegen", nicht "Speichern" - und die Nebenfunktion der Vorlage,
    /// die der Brief uebernimmt: Nach dem Anlegen geht es auf die Bearbeiten-Seite des NEUEN
    /// Datensatzes, wo die Vorbelegungen und die Dateien stehen.
    [Test]
    public void Nach_dem_Anlegen_geht_es_auf_die_Bearbeiten_Seite_des_neuen_Datensatzes()
    {
        handler.NeueId = 31;
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-kunde").Count == 1);
        Assert.That(cut.Find("form.fs-kunde button[type=submit]").TextContent.Trim(), Is.EqualTo("Anlegen"));

        cut.Find("input[name=name]").Change("Buergerverein Nord");
        cut.WaitForState(() => !cut.Find("form.fs-kunde button[type=submit]").HasAttribute("disabled"));
        cut.Find("form.fs-kunde").Submit();

        var navigation = Services.GetRequiredService<NavigationManager>();
        cut.WaitForState(() => navigation.Uri.Contains("kunden/"));
        Assert.That(navigation.Uri, Does.EndWith("/kunden/31/bearbeiten"));
    }

    /// `Rueckmeldung` legt in der Snackbar ab, und `MitDialogen` rendert bewusst keinen
    /// MudSnackbarProvider - `ISnackbar.ShownSnackbars` ist deshalb der beobachtbare Ort
    /// (dieselbe Machart wie in DateilisteTests).
    [Test]
    public void Das_Anlegen_wird_zurueckgemeldet()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-kunde").Count == 1);

        cut.Find("input[name=name]").Change("Buergerverein Nord");
        cut.WaitForState(() => !cut.Find("form.fs-kunde button[type=submit]").HasAttribute("disabled"));
        cut.Find("form.fs-kunde").Submit();

        var snackbar = Services.GetRequiredService<ISnackbar>();
        cut.WaitForState(() => snackbar.ShownSnackbars.Any());
        Assert.That(snackbar.ShownSnackbars.Select(s => s.Message?.ToString()),
            Does.Contain("Kunde angelegt."));
    }

    /// Beim Anlegen gibt es kein Statusfeld (CreateKundeDto kennt keines, der Server setzt
    /// ERSTANFRAGE) und keine der sieben Vorbelegungen fuer neue Termine - genau wie in der
    /// Vorlage. Ein Feld, das der Server gar nicht annimmt, waere ein Versprechen ins Leere.
    [Test]
    public void Die_Anlegen_Seite_zeigt_weder_Status_noch_die_Vorbelegungen()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-kunde").Count == 1);

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("input[name=status]"), Is.Empty);
            foreach (var feld in new[]
                     {
                         "standard-auftrittsort", "standard-auftrittsort-uhrzeit", "standard-treffpunkt",
                         "standard-treffpunkt-uhrzeit", "standard-ablaufplan", "standard-dauer-gesamt",
                         "standard-dauer-auftritt",
                     })
                Assert.That(cut.FindAll($"[name={feld}]"), Is.Empty, $"{feld} gehoert nicht auf die Anlegen-Seite.");
        });
    }

    /// Befund B9: Beim Aendern lief der Name durch `FeldEingabe.Geaendert` und wurde damit
    /// getrimmt, beim Anlegen ging er ungetrimmt hinaus. Ein Name mit Randleerzeichen blieb
    /// dann dauerhaft so stehen: Beim naechsten Speichern derselben Seite trimmt `Geaendert`
    /// beide Seiten und erkennt keine Aenderung mehr.
    [Test]
    public void Der_Name_wird_beim_Anlegen_getrimmt()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-kunde").Count == 1);

        cut.Find("input[name=name]").Change("  Buergerverein Nord  ");

        cut.WaitForState(() => !cut.Find("form.fs-kunde button[type=submit]").HasAttribute("disabled"));
        cut.Find("form.fs-kunde").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Post));
        Assert.That(handler.Anfragen.Last(a => a.V == HttpMethod.Post).R,
            Does.Contain("\"name\":\"Buergerverein Nord\""));
    }
}
