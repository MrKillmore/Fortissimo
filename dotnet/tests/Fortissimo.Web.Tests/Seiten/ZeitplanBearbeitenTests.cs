using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Zeitplaene;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// <summary>
/// Prüft das Formular, in dem Schalter und Takt eines Laufs eingestellt werden.
/// </summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class ZeitplanBearbeitenTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public ZeitplanAufgabeDto Aufgabe { get; set; } = null!;
        public List<UpdateZeitplanDto> Speicherungen { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            if (anfrage.Method == HttpMethod.Get)
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new[] { Aufgabe }, options: JsonVertrag.Optionen) };

            var dto = (await anfrage.Content!.ReadFromJsonAsync<UpdateZeitplanDto>(JsonVertrag.Optionen, ct))!;
            Speicherungen.Add(dto);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(Aufgabe, options: JsonVertrag.Optionen) };
        }
    }

    private ApiHandler handler = null!;

    private static ZeitplanAufgabeDto Aufgabe(Takt takt) =>
        new("erinnerungen", "Erinnerungen", "Erinnert an offene Zusagen.", true, takt, TaktText.Beschreibe(takt), true,
            null, null, null, null, false, []);

    private static readonly ZeitplanOptionDto[] Optionen =
    [
        new(new LaufOption("abstandWeit", "Abstand weit", "Wie oft, solange die Frist weit weg ist.", LaufOptionArt.ZAHL, "Tage", 7, 1, 365), 7, true),
        new(new LaufOption("grenzeOben", "Obere Grenze", "Mehr Tage als hier gelten als weit weg.", LaufOptionArt.ZAHL, "Tage", 90, 1, 365, "grenzeUnten"), 90, true),
        new(new LaufOption("grenzeUnten", "Untere Grenze", "Bis hierhin gilt kurz vor der Frist.", LaufOptionArt.ZAHL, "Tage", 30, 1, 365), 30, true),
        new(new LaufOption("erinnerungVorTermin", "Erinnerung vor dem Termin", "Schickt drei Tage vorher eine Erinnerung.", LaufOptionArt.SCHALTER, null, 1, 0, 1), 1, true),
    ];

    private IRenderedComponent<ZeitplanBearbeiten> SeiteMitOptionen()
    {
        var takt = Takt.Taeglich(new TimeOnly(7, 0));
        handler = new ApiHandler { Aufgabe = Aufgabe(takt) with { Optionen = Optionen } };
        Services.AddSingleton(ApiMit(handler));
        return Render<ZeitplanBearbeiten>(p => p.Add(c => c.Schluessel, "erinnerungen"));
    }

    private IRenderedComponent<ZeitplanBearbeiten> Seite(Takt takt)
    {
        handler = new ApiHandler { Aufgabe = Aufgabe(takt) };
        Services.AddSingleton(ApiMit(handler));
        return Render<ZeitplanBearbeiten>(p => p.Add(c => c.Schluessel, "erinnerungen"));
    }

    /// <summary>Das Formular beginnt mit dem wirksamen Stand und nennt ihn als Satz.</summary>
    [Test]
    public void Zeigt_den_wirksamen_Stand_als_Satz()
    {
        var cut = Seite(Takt.Taeglich(new TimeOnly(7, 0)));

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Jeden Tag um 7:00 Uhr"));
            Assert.That(cut.Find("input[name=uhrzeit]").GetAttribute("value"), Is.EqualTo("07:00"));
        });
    }

    /// <summary>Eine geänderte Uhrzeit wird mit unverändertem Rest gespeichert, und der Satz folgt der Eingabe.</summary>
    [TestCase("09:15")]
    [TestCase("9:15")]
    [TestCase("9.15")]
    [TestCase(" 09:15:00 ")]
    public void Speichert_die_geaenderte_Uhrzeit(string eingabe)
    {
        var cut = Seite(Takt.Taeglich(new TimeOnly(7, 0)));
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("input[name=uhrzeit]"), Is.Not.Empty));

        cut.Find("input[name=uhrzeit]").Change(eingabe);
        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Jeden Tag um 9:15 Uhr")));
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.That(handler.Speicherungen, Has.Count.EqualTo(1)));
        Assert.That(handler.Speicherungen[0].Aktiv, Is.True);
        Assert.That(handler.Speicherungen[0].Takt, Is.EqualTo(Takt.Taeglich(new TimeOnly(9, 15))));
    }

    /// <summary>Eine Uhrzeit, die es nicht gibt, wird nicht abgeschickt.</summary>
    [TestCase("25:00")]
    [TestCase("abc")]
    [TestCase("18")]
    public void Eine_unmoegliche_Uhrzeit_wird_nicht_gesendet(string eingabe)
    {
        var cut = Seite(Takt.Taeglich(new TimeOnly(7, 0)));
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("input[name=uhrzeit]"), Is.Not.Empty));

        cut.Find("input[name=uhrzeit]").Change(eingabe);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Bitte eine Uhrzeit eintragen")));
        Assert.That(handler.Speicherungen, Is.Empty);
    }

    /// <summary>Wochentage ohne Auswahl werden nicht abgeschickt, sondern am Formular erklärt.</summary>
    [Test]
    public void Wochentage_ohne_Auswahl_werden_nicht_gesendet()
    {
        var cut = Seite(Takt.AnWochentagen(Wochentage.KEIN, new TimeOnly(18, 30)));
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("form"), Is.Not.Empty));

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Bitte mindestens einen Wochentag wählen.")));
        Assert.That(handler.Speicherungen, Is.Empty);
    }

    /// <summary>Eine unlesbare Uhrzeit wird nicht abgeschickt.</summary>
    [Test]
    public void Eine_leere_Uhrzeit_wird_nicht_gesendet()
    {
        var cut = Seite(Takt.Taeglich(new TimeOnly(7, 0)));
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("input[name=uhrzeit]"), Is.Not.Empty));

        cut.Find("input[name=uhrzeit]").Change("");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Bitte eine Uhrzeit eintragen")));
        Assert.That(handler.Speicherungen, Is.Empty);
    }

    /// <summary>Bei „alle paar Stunden“ gibt es keine Uhrzeit, aber die Stundenwahl.</summary>
    [Test]
    public void Alle_paar_Stunden_zeigt_keine_Uhrzeit()
    {
        var cut = Seite(Takt.AlleStunden(6));

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Alle 6 Stunden"));
            Assert.That(cut.FindAll("input[name=uhrzeit]"), Is.Empty);
        });
    }

    /// <summary>Jede Option des Laufs bekommt ein Feld mit dem wirksamen Wert.</summary>
    [Test]
    public void Zeigt_je_Option_ein_Feld_mit_dem_wirksamen_Wert()
    {
        var cut = SeiteMitOptionen();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Find("input[name=option-abstandWeit]").GetAttribute("value"), Is.EqualTo("7"));
            Assert.That(cut.Find("input[name=option-grenzeOben]").GetAttribute("value"), Is.EqualTo("90"));
            Assert.That(cut.Find("input[name=option-grenzeUnten]").GetAttribute("value"), Is.EqualTo("30"));
            Assert.That(cut.FindAll("input[name=option-erinnerungVorTermin]"), Has.Count.EqualTo(1));
        });
    }

    /// <summary>Ein Lauf ohne Optionen zeigt keine Gruppe dafür.</summary>
    [Test]
    public void Lauf_ohne_Optionen_zeigt_keine_Optionsgruppe()
    {
        var cut = Seite(Takt.Taeglich(new TimeOnly(7, 0)));

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("form"), Is.Not.Empty));
        Assert.That(cut.Markup, Does.Not.Contain("Einstellungen dieses Laufs"));
    }

    /// <summary>Geänderte Werte werden mit allen Optionen zum Server geschickt.</summary>
    [Test]
    public void Speichern_sendet_die_geaenderten_Optionswerte()
    {
        var cut = SeiteMitOptionen();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("input[name=option-abstandWeit]"), Is.Not.Empty));

        cut.Find("input[name=option-abstandWeit]").Change("10");
        cut.Find("input[name=option-erinnerungVorTermin]").Change(false);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.That(handler.Speicherungen, Has.Count.EqualTo(1)));
        var gesendet = handler.Speicherungen[0].Optionen!.ToDictionary(o => o.Schluessel, o => o.Wert);
        Assert.That(gesendet, Is.EquivalentTo(new Dictionary<string, int>
        {
            ["abstandWeit"] = 10, ["grenzeOben"] = 90, ["grenzeUnten"] = 30, ["erinnerungVorTermin"] = 0,
        }));
    }

    /// <summary>Eine obere Grenze, die nicht über der unteren liegt, wird nicht abgeschickt, sondern erklärt.</summary>
    [Test]
    public void Ungueltige_Grenzen_blockieren_das_Speichern_und_zeigen_den_Satz()
    {
        var cut = SeiteMitOptionen();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("input[name=option-grenzeOben]"), Is.Not.Empty));

        cut.Find("input[name=option-grenzeOben]").Change("20");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Obere Grenze muss größer sein als Untere Grenze")));
        Assert.That(handler.Speicherungen, Is.Empty);
    }
}
