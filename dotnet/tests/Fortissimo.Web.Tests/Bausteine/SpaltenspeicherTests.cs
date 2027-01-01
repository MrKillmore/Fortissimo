using System.Text.Json;
using Fortissimo.Web.Bausteine;

namespace Fortissimo.Web.Tests.Bausteine;

/// Das Gegenstueck zu TabelleTests: Dort steht die Attrappe fuer den Speicher, hier der
/// echte `Spaltenspeicher` selbst - inklusive des Schluessels, unter dem er ablegt, und
/// der Zusage, dass er den Server nie erreicht.
public class SpaltenspeicherTests
{
    [Test]
    public async Task Eine_abgewaehlte_Spalte_verschwindet_beim_naechsten_Laden()
    {
        var speicher = new Spaltenspeicher(new BrowserSpeicherFake());

        await speicher.Speichere("mitglieder", new SpaltenStand(["Telefon"], []));
        var stand = await speicher.Lade("mitglieder");

        Assert.That(stand.Verborgen, Is.EqualTo(new HashSet<string> { "Telefon" }));
    }

    [Test]
    public async Task Legt_den_Stand_unter_dem_erwarteten_Schluessel_ab()
    {
        var browser = new BrowserSpeicherFake();
        var speicher = new Spaltenspeicher(browser);

        await speicher.Speichere("mitglieder", new SpaltenStand(["Telefon"], []));

        var roh = await browser.Lese("fortissimo.spalten.mitglieder");
        Assert.That(roh, Is.Not.Null);
        Assert.That(JsonSerializer.Deserialize<SpaltenStand>(roh!)!.Verborgen, Does.Contain("Telefon"));
    }

    /// <summary>A layout saved by an earlier version keeps applying.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [Test]
    public async Task Liest_einen_im_bisherigen_Format_abgelegten_Stand()
    {
        var browser = new BrowserSpeicherFake();
        await browser.Schreibe("fortissimo.spalten.kunden",
            """{"Verborgen":["Telefon"],"Breiten":{"Name":180},"Angepasst":true}""");

        var stand = await new Spaltenspeicher(browser).Lade("kunden");

        Assert.Multiple(() =>
        {
            Assert.That(stand.Verborgen, Is.EquivalentTo(new[] { "Telefon" }));
            Assert.That(stand.Breiten["Name"], Is.EqualTo(180));
            Assert.That(stand.Angepasst, Is.True);
        });
    }

    /// <summary>A damaged entry yields the default layout instead of an error.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [Test]
    public async Task Ein_beschaedigter_Eintrag_liefert_den_Standard()
    {
        var browser = new BrowserSpeicherFake();
        await browser.Schreibe("fortissimo.spalten.kunden", "{kaputt");

        var stand = await new Spaltenspeicher(browser).Lade("kunden");

        Assert.That(stand.Verborgen, Is.Empty);
    }

    [Test]
    public async Task Ein_unbekannter_Schluessel_liefert_den_Standard()
    {
        var speicher = new Spaltenspeicher(new BrowserSpeicherFake());

        var stand = await speicher.Lade("nie-gespeichert");

        // Nicht gegen SpaltenStand.Leer() per Is.EqualTo: HashSet/Dictionary vergleichen
        // per Referenz, zwei frische leere Instanzen waeren nie gleich, obwohl beide leer
        // sind - deshalb die Inhalte einzeln pruefen.
        Assert.That(stand.Verborgen, Is.Empty);
        Assert.That(stand.Breiten, Is.Empty);
    }

    /// Belegt die Zusage aus Spaltenspeicher.cs woertlich: eine Ansichtssache dieses
    /// Geraets, keine Stammdatenpflege - eine Spaltenaenderung darf den Server nie
    /// erreichen.
    ///
    /// Eine fruehere Fassung dieses Tests baute eine `Api`-Instanz auf einer eigenen,
    /// unverbundenen `HttpMessageHandler`-Attrappe auf und pruefte, dass die nie
    /// aufgerufen wurde - das war denknotwendig immer gruen, weil `Spaltenspeicher` gar
    /// keine Verbindung zu dieser Instanz hatte (Korrekturrunde 1). Diese Fassung prueft
    /// stattdessen die tatsaechliche Konstruktorsignatur: Ein kuenftiger Architekturbruch,
    /// der `Spaltenspeicher` eine Abhaengigkeit zu `HttpClient` oder `Api` gibt, wirft
    /// diesen Test tatsaechlich um.
    [Test]
    public void Haengt_an_keiner_Stelle_von_HttpClient_oder_der_Api_ab()
    {
        var konstruktor = typeof(Spaltenspeicher).GetConstructors().Single();
        var parameterTypen = konstruktor.GetParameters().Select(p => p.ParameterType);

        Assert.That(parameterTypen, Has.None.Matches<Type>(
            t => t == typeof(HttpClient) || t == typeof(Fortissimo.Web.Api.Api)));
    }
}
