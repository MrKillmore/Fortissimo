using Fortissimo.Web.Common;

namespace Fortissimo.Web.Tests.Common;

/// Das erzeugte Passwort geht muendlich von einem Administrator an eine Person weiter - es
/// darf keine verwechselbaren Zeichen enthalten, und es muss die Serverpruefung bestehen,
/// ohne dass es jemand nachzaehlt.
public class PasswortgeneratorTests
{
    [Test]
    public void Hat_die_erwartete_Form()
    {
        var passwort = Passwortgenerator.Erzeuge();

        Assert.That(passwort, Has.Length.EqualTo(19), "16 Zeichen plus drei Bindestriche.");
        Assert.That(passwort.Split('-'), Has.Length.EqualTo(4));
        Assert.That(passwort.Split('-').All(g => g.Length == 4), Is.True);
    }

    /// Laenger als die Mindestlaenge - sonst liefe ein erzeugtes Passwort in den 400 der
    /// Serverpruefung, und der Administrator saehe eine Fehlermeldung fuer etwas, das die
    /// Oberflaeche selbst vorgeschlagen hat.
    [Test]
    public void Erfuellt_die_Mindestlaenge_ohne_die_Bindestriche()
    {
        Assert.That(Passwortgenerator.Erzeuge().Replace("-", "").Length,
            Is.GreaterThanOrEqualTo(Passwortregeln.Mindestlaenge));
    }

    [Test]
    public void Enthaelt_keine_verwechselbaren_Zeichen()
    {
        var alles = string.Concat(Enumerable.Range(0, 200).Select(_ => Passwortgenerator.Erzeuge()));

        Assert.That(alles.Where(c => c != '-').All(char.IsLetterOrDigit), Is.True);
        foreach (var verboten in "0O1lI")
            Assert.That(alles, Does.Not.Contain(verboten.ToString()), $"'{verboten}' ist verwechselbar.");
    }

    /// Zwei Aufrufe duerfen nicht dasselbe liefern - ein festverdrahteter Rueckgabewert
    /// bestuende alle Formpruefungen oben.
    [Test]
    public void Liefert_bei_jedem_Aufruf_etwas_anderes()
    {
        var hundert = Enumerable.Range(0, 100).Select(_ => Passwortgenerator.Erzeuge()).ToHashSet();
        Assert.That(hundert, Has.Count.EqualTo(100));
    }
}
