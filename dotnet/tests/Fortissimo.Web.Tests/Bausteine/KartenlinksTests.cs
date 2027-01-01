using Bunit;
using Fortissimo.Web.Bausteine;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;

namespace Fortissimo.Web.Tests.Bausteine;

/// **Befund B10 der Modulpruefung der Terminliste.** `Kartenlinks` entstand in Teilplan 4d
/// als geteilter Baustein aus zwei inline stehenden Bloecken in `TerminKarte` - ohne einen
/// einzigen Test, obwohl jeder andere Baustein dieses Projekts eine eigene Testklasse hat.
/// Die Extraktion lief damit ohne Netz.
///
/// Geprueft wird, worauf es ankommt: die URL-Schemata beider Ziele, die beiden
/// `aria-label` - und die Bedienzielgroesse, aber ueber die EIGENE Klasse, nicht ueber
/// eine MudBlazor-Groessenstufe: eine Zusicherung auf `mud-icon-button-size-medium` waere
/// eine Zusicherung auf fremde Vorgabewerte, die sich mit dem naechsten Paket aendern.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class KartenlinksTests : BunitContext
{
    [SetUp]
    public void Setup()
    {
        Services.AddMudServices();
        Services.AddScoped<Ladeanzeige>();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<Kartenlinks> Gerendert(string ort, string? beschreibung = null) =>
        Render<Kartenlinks>(p =>
        {
            p.Add(c => c.Ort, ort);
            if (beschreibung is not null) p.Add(c => c.Beschreibung, beschreibung);
        });

    /// Beide Dienste oeffnen ueber ein reines URL-Schema ohne Anmeldung, und der Ortstext
    /// geht als Suchbegriff mit - damit auch eine unvollstaendige Angabe ein Ziel findet.
    /// Der Umlaut und das Komma muessen dabei kodiert sein, sonst zerfaellt die Adresse.
    [Test]
    public void Fuehrt_zu_Google_Maps_und_zu_Apple_Maps()
    {
        var cut = Gerendert("Marktplatz, Grolland");

        var ziele = cut.FindAll("a").Select(a => a.GetAttribute("href")).ToList();
        Assert.That(ziele, Is.EqualTo(new[]
        {
            "https://www.google.com/maps/search/?api=1&query=Marktplatz%2C%20Grolland",
            "https://maps.apple.com/?q=Marktplatz%2C%20Grolland",
        }));
    }

    /// Nur das Symbol, keine Beschriftung - der Dienstname steht im `aria-label`. Ohne den
    /// Zusatz `Beschreibung` hiessen auf der Terminseite vier Knoepfe gleich, und ein
    /// Vorleseprogramm koennte sie nicht auseinanderhalten.
    [Test]
    public void Nennt_Dienst_und_Beschreibung_im_ariaLabel()
    {
        var cut = Gerendert("Marktplatz", "Auftrittsort");

        Assert.That(cut.FindAll("a").Select(a => a.GetAttribute("aria-label")), Is.EqualTo(new[]
        {
            "Auftrittsort bei Google Maps öffnen",
            "Auftrittsort bei Apple Maps öffnen",
        }));
    }

    /// Ohne eigene Angabe heisst es schlicht "Ort" - eine Karte ohne zwei gleichnamige
    /// Knoepfe braucht die Unterscheidung nicht.
    [Test]
    public void Ohne_Beschreibung_heisst_es_Ort()
    {
        var cut = Gerendert("Marktplatz");

        Assert.That(cut.Find("a").GetAttribute("aria-label"), Is.EqualTo("Ort bei Google Maps öffnen"));
    }

    /// Ein neuer Tab, und ohne Verweisgeber - das offene Formular soll nicht verloren gehen,
    /// und die Adresse des Vereins geht den Kartendienst nichts an.
    [Test]
    public void Oeffnet_in_einem_neuen_Tab_ohne_Verweisgeber()
    {
        var cut = Gerendert("Marktplatz");

        foreach (var ziel in cut.FindAll("a"))
        {
            Assert.That(ziel.GetAttribute("target"), Is.EqualTo("_blank"));
            Assert.That(ziel.GetAttribute("rel"), Does.Contain("noreferrer"));
        }
    }

    /// **Befund L1 der Handpruefung von Teilplan 4d.** Aufgabe 1 hat den Bausteinen beim
    /// Herausziehen aus `TerminKarte` ein `Size="Size.Small"` mitgegeben, das dort vorher
    /// nicht stand - im Browser gemessen **26 x 26 px**, waehrend der Sprungknopf des
    /// `Auswahlfeld` daneben 48 x 48 misst. `docs/konzept/19` fordert 44-px-Ziele; die
    /// Kartenknoepfe waren damit das kleinste Bedienziel des Projekts, ausgerechnet auf
    /// `/mein/termine`, das man am Strassenrand mit dem Daumen bedient.
    ///
    /// Zugesichert wird hier, was bUnit sehen kann: die eigene Klasse (an der die 44px in
    /// `app.css` haengen) und die Abwesenheit der kleinen Groessenstufe. Die Pixelzahl
    /// selbst ist die Browserprobe.
    /// SABOTAGE: In `Kartenlinks.razor` `Class="fs-kartenknopf"` durch `Size="Size.Small"`
    /// ersetzen -> dieser Test wird rot.
    [Test]
    public void Beide_Knoepfe_tragen_das_44px_Bedienziel()
    {
        var cut = Gerendert("Marktplatz", "Treffpunkt");

        var knoepfe = cut.FindAll("a");
        Assert.That(knoepfe, Has.Count.EqualTo(2));
        foreach (var knopf in knoepfe)
        {
            Assert.That(knopf.ClassName, Does.Contain("fs-kartenknopf"));
            Assert.That(knopf.ClassName, Does.Not.Contain("mud-icon-button-size-small"));
        }
    }
}
