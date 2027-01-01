using Fortissimo.Api.Statistik;
using Fortissimo.Shared;

namespace Fortissimo.Api.Tests.Statistik;

/// <summary>Represents the tests of <see cref="Zaehlregeln"/>.</summary>
public class ZaehlregelnTests
{
    /// <summary>Checks when the price of an appointment counts as income.</summary>
    /// <param name="status">The status of the appointment.</param>
    /// <param name="rechnung">The status of its invoice, if any.</param>
    /// <param name="erwartet">The expected result.</param>
    [TestCase(TerminStatus.ABGESCHLOSSEN, null, true)]
    [TestCase(TerminStatus.ABGESCHLOSSEN, RechnungStatus.STORNIERT, false)]
    [TestCase(TerminStatus.DURCHGEFUEHRT, null, false)]
    [TestCase(TerminStatus.DURCHGEFUEHRT, RechnungStatus.OFFEN, true)]
    [TestCase(TerminStatus.DURCHGEFUEHRT, RechnungStatus.BEZAHLT, true)]
    [TestCase(TerminStatus.STORNIERT, RechnungStatus.BEZAHLT, false)]
    [TestCase(TerminStatus.BESTAETIGT, RechnungStatus.OFFEN, false)]
    public void Einnahme_zaehlt_nach_Status_und_Rechnung(TerminStatus status, RechnungStatus? rechnung, bool erwartet) =>
        Assert.That(Zaehlregeln.EinnahmeZaehlt(status, rechnung), Is.EqualTo(erwartet));
}
