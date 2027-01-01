using Fortissimo.Shared.Zeitplaene;

namespace Fortissimo.Api.Tests.Zeitplan;

/// <summary>
/// Prüft die Regeln, nach denen die Optionen eines Laufs eingetragen werden dürfen.
/// </summary>
public class LaufOptionPruefungTests
{
    private static readonly LaufOption Unten = new("unten", "Untere Grenze", "Ab hier gilt der nahe Abstand.", LaufOptionArt.ZAHL, "Tage", 30, 1, 365);

    private static readonly LaufOption Oben = new(
        "oben", "Obere Grenze", "Ab hier gilt der weite Abstand.", LaufOptionArt.ZAHL, "Tage", 90, 1, 365, MussGroesserSeinAls: "unten");

    private static readonly LaufOption Schalter = new("an", "Erinnerung an", "Schaltet die Erinnerung ein.", LaufOptionArt.SCHALTER, null, 1, 0, 1);

    private static readonly IReadOnlyList<LaufOption> Optionen = [Oben, Unten, Schalter];

    private static IReadOnlyDictionary<string, int> Werte(params (string Schluessel, int Wert)[] eintraege) =>
        eintraege.ToDictionary(e => e.Schluessel, e => e.Wert);

    /// <summary>Gültige Werte und gar keine Werte ergeben keinen Fehler.</summary>
    [Test]
    public void Gueltige_Werte_haben_keinen_Fehler()
    {
        Assert.That(LaufOptionPruefung.Fehler(Optionen, Werte(("oben", 90), ("unten", 30))), Is.Null);
        Assert.That(LaufOptionPruefung.Fehler(Optionen, Werte()), Is.Null);
    }

    /// <summary>Ein Wert außerhalb von Minimum und Maximum wird mit dem Namen der Option abgewiesen.</summary>
    [TestCase(0)]
    [TestCase(366)]
    public void Wert_ausserhalb_des_Bereichs_wird_abgewiesen(int wert)
    {
        var fehler = LaufOptionPruefung.Fehler(Optionen, Werte(("unten", wert)));

        Assert.That(fehler, Does.Contain("Untere Grenze").And.Contain("zwischen 1 und 365"));
    }

    /// <summary>Die obere Grenze muss echt größer sein als die untere.</summary>
    [TestCase(30, 30)]
    [TestCase(20, 30)]
    public void Obere_Grenze_muss_groesser_sein_als_die_untere(int oben, int unten)
    {
        var fehler = LaufOptionPruefung.Fehler(Optionen, Werte(("oben", oben), ("unten", unten)));

        Assert.That(fehler, Does.Contain("Obere Grenze").And.Contain("Untere Grenze").And.Contain("größer"));
    }

    /// <summary>Eine Obergrenze knapp über der unteren ist erlaubt.</summary>
    [Test]
    public void Obere_Grenze_knapp_ueber_der_unteren_ist_erlaubt()
    {
        Assert.That(LaufOptionPruefung.Fehler(Optionen, Werte(("oben", 31), ("unten", 30))), Is.Null);
    }

    /// <summary>Ein fehlender Wert zählt als seine Vorgabe, auch beim Vergleich der Grenzen.</summary>
    [Test]
    public void Fehlender_Wert_zaehlt_als_Vorgabe()
    {
        var fehler = LaufOptionPruefung.Fehler(Optionen, Werte(("unten", 95)));

        Assert.That(fehler, Does.Contain("Obere Grenze").And.Contain("größer"));
    }

    /// <summary>Eine unbekannte Kennung wird abgewiesen.</summary>
    [Test]
    public void Unbekannte_Kennung_wird_abgewiesen()
    {
        Assert.That(LaufOptionPruefung.Fehler(Optionen, Werte(("gibtEsNicht", 1))), Is.Not.Null);
    }

    /// <summary>Ein Schalter kennt nur 0 und 1.</summary>
    [Test]
    public void Schalter_erlaubt_nur_0_und_1()
    {
        Assert.That(LaufOptionPruefung.Fehler(Optionen, Werte(("an", 0))), Is.Null);
        Assert.That(LaufOptionPruefung.Fehler(Optionen, Werte(("an", 1))), Is.Null);
        Assert.That(LaufOptionPruefung.Fehler(Optionen, Werte(("an", 2))), Is.Not.Null);
    }
}
