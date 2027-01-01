using Fortissimo.Web.Bausteine;

namespace Fortissimo.Web.Tests.Bausteine;

/// <summary>
/// Prüft die Meldung, die am Ende eines Hochladens mehrerer Dateien steht.
/// </summary>
public class HochladeberichtTests
{
    /// <summary>Bei genau einer Datei bleibt es beim gewohnten Satz.</summary>
    [Test]
    public void Eine_gelungene_Datei_meldet_den_gewohnten_Satz()
    {
        var bericht = new Hochladebericht(1);
        bericht.Gelungen();

        Assert.That(bericht.Text, Is.EqualTo("Datei hochgeladen."));
        Assert.That(bericht.AllesGelungen, Is.True);
    }

    /// <summary>Mehrere gelungene Dateien werden gezählt.</summary>
    [Test]
    public void Mehrere_gelungene_Dateien_werden_gezaehlt()
    {
        var bericht = new Hochladebericht(3);
        for (var i = 0; i < 3; i++) bericht.Gelungen();

        Assert.That(bericht.Text, Is.EqualTo("3 Dateien hochgeladen."));
    }

    /// <summary>Eine gescheiterte Datei wird mit Namen und Grund genannt.</summary>
    [Test]
    public void Eine_gescheiterte_Datei_wird_mit_Namen_und_Grund_genannt()
    {
        var bericht = new Hochladebericht(3);
        bericht.Gelungen();
        bericht.Gescheitert("Konzert.mp4", "Datei ist zu groß (maximal 100 MB)");
        bericht.Gelungen();

        Assert.That(bericht.Text, Is.EqualTo(
            "2 von 3 Dateien hochgeladen. Nicht hochgeladen: Konzert.mp4 (Datei ist zu groß (maximal 100 MB))."));
        Assert.That(bericht.AllesGelungen, Is.False);
        Assert.That(bericht.NichtsGelungen, Is.False);
        Assert.That(bericht.GelungenAnzahl, Is.EqualTo(2));
    }

    /// <summary>Mehrere gescheiterte Dateien stehen durch Semikolon getrennt.</summary>
    [Test]
    public void Mehrere_gescheiterte_Dateien_stehen_durch_Semikolon_getrennt()
    {
        var bericht = new Hochladebericht(3);
        bericht.Gelungen();
        bericht.Gescheitert("a.pdf", "zu groß");
        bericht.Gescheitert("b.pdf", "Verbindung fehlgeschlagen");

        Assert.That(bericht.Text, Does.EndWith("Nicht hochgeladen: a.pdf (zu groß); b.pdf (Verbindung fehlgeschlagen)."));
    }

    /// <summary>Scheitern alle Dateien, ist nichts gelungen und es heißt „0 von n“.</summary>
    [Test]
    public void Scheitern_alle_Dateien_heisst_es_null_von_n()
    {
        var bericht = new Hochladebericht(2);
        bericht.Gescheitert("a.pdf", "zu groß");
        bericht.Gescheitert("b.pdf", "zu groß");

        Assert.That(bericht.NichtsGelungen, Is.True);
        Assert.That(bericht.AllesGelungen, Is.False);
        Assert.That(bericht.Text, Does.StartWith("0 von 2 Dateien hochgeladen."));
    }
}
