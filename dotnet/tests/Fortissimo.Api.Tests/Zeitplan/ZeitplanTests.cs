using Fortissimo.Api.Zeitplan;

namespace Fortissimo.Api.Tests.Zeitplan;

public class ZeitplanTests
{
    [Test]
    public void Rechnet_in_Europe_Berlin_Sommerzeit()
    {
        // 03:40 Berlin (CEST = UTC+2) am 9.9. ist 01:40 UTC.
        var naechster = ZeitplanDienst.NaechsterLauf("40 3 * * *", new DateTime(2026, 9, 9, 0, 0, 0, DateTimeKind.Utc));
        Assert.That(naechster, Is.EqualTo(new DateTime(2026, 9, 9, 1, 40, 0, DateTimeKind.Utc)));
    }

    [Test]
    public void Rechnet_in_Europe_Berlin_Winterzeit()
    {
        var naechster = ZeitplanDienst.NaechsterLauf("0 7 * * *", new DateTime(2026, 1, 10, 6, 30, 0, DateTimeKind.Utc));
        Assert.That(naechster, Is.EqualTo(new DateTime(2026, 1, 11, 6, 0, 0, DateTimeKind.Utc)));
    }
}
