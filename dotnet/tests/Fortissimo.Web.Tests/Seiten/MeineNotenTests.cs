using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Mein;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Seiten.Mein;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fortissimo.Web.Tests.Seiten;

/// Das Notenarchiv im Mitgliederbereich - lesend.
///
/// Geprüft wird, was jemand sieht und anklicken kann: welche Stücke stehen da, welche sind
/// als Repertoire ausgezeichnet, und wo gibt es eine Vorschau. Nicht geprüft wird, wie der
/// Vorschaudialog innen aussieht - das ist seine eigene Sache.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class MeineNotenTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<MeinMusikstueckDto> Noten { get; set; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(Noten, options: JsonVertrag.Optionen),
            });
    }

    private static MeinMusikstueckDto Stueck(string titel, bool repertoire = false,
        params MeineNotendateiDto[] dateien) =>
        new(titel.GetHashCode() & 0x7fffffff, titel, "div.", null, null, "Marschmusik", "Marsch",
            repertoire, null, null, null, null, [.. dateien]);

    private static MeineNotendateiDto Datei(int id, string name, string mime) => new(id, name, mime, 1024);

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    private IRenderedComponent<Noten> Gerendert()
    {
        var cut = Render<Noten>();
        cut.WaitForState(() => !cut.Markup.Contains("Wird geladen"));
        return cut;
    }

    [Test]
    public void Zeigt_die_Stuecke_mit_ihren_Dateien()
    {
        handler.Noten =
        [
            Stueck("Alte Kameraden", dateien: Datei(1, "stimme1.pdf", "application/pdf")),
            Stueck("Preußens Gloria"),
        ];

        var cut = Gerendert();

        Assert.That(cut.Markup, Does.Contain("Alte Kameraden"));
        Assert.That(cut.Markup, Does.Contain("stimme1.pdf"));
        Assert.That(cut.Markup, Does.Contain("Keine Noten hinterlegt."), "das zweite Stück hat keine");
    }

    /// **Nicht allein die Farbe.** Wer Farben schlecht unterscheidet, sähe sonst keinen
    /// Unterschied - deshalb trägt das Repertoire-Stück zusätzlich einen Stern.
    [Test]
    public void Repertoire_Stuecke_sind_ausgezeichnet()
    {
        handler.Noten = [Stueck("Alte Kameraden", repertoire: true), Stueck("Irgendwas")];

        var cut = Gerendert();

        Assert.That(cut.FindAll(".fs-repertoire"), Has.Count.EqualTo(1), "genau ein Stück ist Repertoire");
        Assert.That(cut.Find(".fs-repertoire").TextContent.Trim(), Is.EqualTo("Alte Kameraden"));
        Assert.That(cut.Markup, Does.Contain("Gehört zum Repertoire"), "der Stern trägt dieselbe Aussage");
    }

    /// Eine Vorschau gibt es nur, wo der Browser auch etwas zeigen kann. Ein Knopf, der
    /// einen leeren Rahmen öffnet, wäre schlimmer als keiner.
    [Test]
    public void Nur_anzeigbare_Dateien_bekommen_ein_Vorschau_Symbol()
    {
        handler.Noten =
        [
            Stueck("Mit PDF", dateien: Datei(1, "stimme.pdf", "application/pdf")),
            Stueck("Mit Aufnahme", dateien: Datei(2, "probe.mp3", "audio/mpeg")),
            Stueck("Mit Archiv", dateien: Datei(3, "alles.zip", "application/zip")),
        ];

        var cut = Gerendert();

        // Drei Dateien, aber nur zwei davon kann der Browser zeigen oder abspielen.
        Assert.That(cut.FindAll(".fs-notenvorschau"), Has.Count.EqualTo(2));
        Assert.That(cut.FindAll(".fs-notendatei"), Has.Count.EqualTo(3), "herunterladen geht bei allen");
    }

    /// Gesucht wird über Titel UND Komponist - beides sind Angaben, nach denen jemand ein
    /// Stück sucht, das er im Kopf hat.
    [Test]
    public void Die_Suche_grenzt_die_Liste_ein()
    {
        handler.Noten = [Stueck("Alte Kameraden"), Stueck("Preußens Gloria")];

        var cut = Gerendert();
        cut.Find("input[type=search]").Input("Gloria");

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Not.Contain("Alte Kameraden")));
        Assert.That(cut.Markup, Does.Contain("Preußens Gloria"));
    }

    [Test]
    public void Ohne_Noten_sagt_die_Seite_das()
    {
        handler.Noten = [];

        var cut = Gerendert();

        Assert.That(cut.Markup, Does.Contain("Im Notenarchiv steht noch nichts."));
    }
}
