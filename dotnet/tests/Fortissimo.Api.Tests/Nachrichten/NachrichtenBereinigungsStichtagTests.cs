using Fortissimo.Api.Nachrichten;

namespace Fortissimo.Api.Tests.Nachrichten;

/// Reine Funktionstests ohne Datenbank (siehe nachrichten.service.spec.ts:
/// "legt den Stichtag drei Monate vor jetzt") - bewusst eine eigene, DB-lose Testklasse
/// statt in NachrichtenServiceTests: die dortige [TearDown] setzt eine per Setup()
/// aufgebaute Datenbank voraus, die diese reinen Funktionstests nicht brauchen.
public class NachrichtenBereinigungsStichtagTests
{
    [Test]
    public void AUFBEWAHRUNG_MONATE_ist_drei() => Assert.That(NachrichtenService.AufbewahrungMonate, Is.EqualTo(3));

    [Test]
    public void BereinigungsStichtag_liegt_drei_Monate_vor_jetzt()
    {
        // Beide Zeitpunkte liegen in der Sommerzeit (CEST, UTC+2) - keine Zeitzonen-Umrechnung
        // faellig, reine Kalendermonats-Subtraktion.
        var stichtag = NachrichtenService.BereinigungsStichtag(new DateTime(2026, 9, 9, 12, 0, 0, DateTimeKind.Utc));
        Assert.That(stichtag, Is.EqualTo(new DateTime(2026, 6, 9, 12, 0, 0, DateTimeKind.Utc)));
    }

    [Test]
    public void BereinigungsStichtag_rechnet_ueber_den_Sommerzeit_Wechsel_in_Europe_Berlin()
    {
        // 9.1.2027 12:00 UTC = 13:00 Berlin (CET, UTC+1). Drei Monate zurueck in Berliner
        // Ortszeit: 9.10.2026 13:00 Berlin - zu diesem Zeitpunkt gilt in Berlin bereits wieder
        // Sommerzeit (CEST, UTC+2, die Winterzeit beginnt erst Ende Oktober), also 11:00 UTC.
        // Eine reine UTC-Subtraktion (jetzt.AddMonths(-3), ohne Zeitzonenumrechnung) laege bei
        // 12:00 UTC - eine Stunde daneben. Pinned literals auf beiden Seiten (siehe
        // Vorgabe: kein Test, dessen Erwartung aus demselben Ausdruck wie die Pruefung kommt).
        var stichtag = NachrichtenService.BereinigungsStichtag(new DateTime(2027, 1, 9, 12, 0, 0, DateTimeKind.Utc));
        Assert.That(stichtag, Is.EqualTo(new DateTime(2026, 10, 9, 11, 0, 0, DateTimeKind.Utc)));
    }
}
