using Fortissimo.Web.Common;

namespace Fortissimo.Web.Tests.Common;

/// Hin- und Rueckweg der Eurobetrag-Eingabe - VersucheCent parst immer nach de-DE
/// (unabhaengig von der Spracheinstellung des Systems, siehe Anzeige.Euro_formatiert_deutsch
/// zur Begruendung, warum das im Test ueberhaupt sichtbar wird). AlsEingabe muss denselben
/// Weg zurueck gehen, sonst laufen Formular-Vorbelegung und Server-Erwartung kulturell
/// auseinander (Abschlusspruefung 4b, KLEIN 2).
public class GeldbetragTests
{
    [TestCase(0, "0,00")]
    [TestCase(1250, "12,50")]
    [TestCase(123456789, "1234567,89")]
    public void AlsEingabe_formatiert_deutsch(int cent, string erwartet)
    {
        Assert.That(Geldbetrag.AlsEingabe(cent), Is.EqualTo(erwartet));
    }

    [Test]
    public void AlsEingabe_zeigt_bei_null_einen_leeren_Text()
    {
        Assert.That(Geldbetrag.AlsEingabe(null), Is.EqualTo(""));
    }

    [TestCase("12,50", 1250)]
    [TestCase("12.50", 1250)]
    [TestCase("0", 0)]
    public void VersucheCent_liest_Komma_und_Punkt(string eingabe, int erwartet)
    {
        Assert.That(Geldbetrag.VersucheCent(eingabe, out var cent), Is.True);
        Assert.That(cent, Is.EqualTo(erwartet));
    }

    [Test]
    public void VersucheCent_lehnt_ein_negatives_Vorzeichen_ab()
    {
        Assert.That(Geldbetrag.VersucheCent("-5,00", out _), Is.False);
    }

    /// AlsEingabe(VersucheCent(text)) muss wieder denselben Text ergeben, sonst zeigte ein
    /// erneut geoeffneter Dialog einen anderen Wert, als eben eingegeben wurde.
    [TestCase("12,50")]
    [TestCase("0,00")]
    [TestCase("999,99")]
    public void Rundtrip_ueber_Cent_ergibt_denselben_Text(string text)
    {
        Geldbetrag.VersucheCent(text, out var cent);
        Assert.That(Geldbetrag.AlsEingabe(cent), Is.EqualTo(text));
    }
}
