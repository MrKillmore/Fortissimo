using Fortissimo.Api.Rechnungen;

namespace Fortissimo.Api.Tests.Rechnungen;

/// Portiert backend/src/rechnungen/steuer.spec.ts woertlich - das ist die Spezifikation
/// fuer die Steuerarithmetik. Jeder erwartete Wert ist ein fixes Literal, nie derselbe
/// Ausdruck wie die Berechnung selbst.
public class SteuerTests
{
    [Test]
    public void Rechnet_den_ermaessigten_Satz_aus_dem_Endpreis_heraus()
    {
        // 500,00 EUR brutto bei 7 %: netto 467,29 EUR, Steuer 32,71 EUR.
        Assert.That(Steuer.AusBrutto(50000, 7), Is.EqualTo(3271));
    }

    [Test]
    public void Schlaegt_die_Steuer_nicht_auf()
    {
        // Der frueher benutzte Aufschlag (Brutto * Satz / 100) haette 3500 ergeben.
        Assert.That(Steuer.AusBrutto(50000, 7), Is.LessThan(3500));
    }

    [Test]
    public void Rechnet_auch_den_Regelsatz_heraus()
    {
        // 119,00 EUR brutto bei 19 % ergibt genau 19,00 EUR Steuer.
        Assert.That(Steuer.AusBrutto(11900, 19), Is.EqualTo(1900));
    }

    [Test]
    public void Liefert_keine_Steuer_wenn_kein_Satz_gilt()
    {
        Assert.That(Steuer.AusBrutto(50000, 0), Is.EqualTo(0));
    }

    [Test]
    public void Rundet_auf_volle_Cent()
    {
        Assert.That(Steuer.AusBrutto(10001, 7), Is.EqualTo(654));
    }
}
