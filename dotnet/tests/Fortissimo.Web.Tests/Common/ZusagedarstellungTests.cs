using Fortissimo.Shared;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Tests.Common;

/// `Zusagedarstellung` liefert die deutschen Beschriftungen der beiden Statuswerte, die an
/// einer Zusage haengen. `Text(ZusageStatus)` war ueber die Zusagenliste abgedeckt,
/// `Text(TerminStatus)` dagegen vollstaendig ungeprueft: Die Fixture aller Zusagentests
/// steht auf DURCHGEFUEHRT, und keine Zusicherung las die Spalte "Termin-Status". Eine
/// Sabotage (`BESTAETIGT => "Angefragt"`) blieb gruen (Befund B6 der Nachpruefung).
///
/// Besonders heimtueckisch ist dabei der `_ =>`-Zweig: Er faengt alles Unbekannte als
/// "Storniert" ab, eine falsche Zuordnung wird also nie zu einer Raute oder einem leeren
/// Feld, sondern immer zu einem plausiblen falschen Wort. Zur Laufzeit staende ein
/// bestaetigter Termin als "Angefragt" in der Liste - und niemand merkte, dass die Zusage
/// laengst verbindlich ist. Der Baustein wandert in 4d in die Terminseite und die
/// Anwesenheitsliste; eine falsche Beschriftung ginge mit.
///
/// Kein `BunitContext`: Hier wird nichts gerendert, es ist ein reiner Unit-Test wie
/// `MitgliederfilterTests`.
public class ZusagedarstellungTests
{
    /// Jeder der fuenf Terminstatus einzeln - ein `_ =>`-Zweig, der vier davon zusammen
    /// abfaengt, faellt nur so auf.
    [TestCase(TerminStatus.ANGEFRAGT, "Angefragt")]
    [TestCase(TerminStatus.VERFUEGBARKEIT_WIRD_GEKLAERT, "Verfügbarkeit wird geklärt")]
    [TestCase(TerminStatus.BESTAETIGT, "Bestätigt")]
    [TestCase(TerminStatus.DURCHGEFUEHRT, "Durchgeführt")]
    [TestCase(TerminStatus.STORNIERT, "Storniert")]
    public void Jeder_Terminstatus_traegt_seinen_deutschen_Klartext(TerminStatus status, string erwartet) =>
        Assert.That(Zusagedarstellung.Text(status), Is.EqualTo(erwartet));

    [TestCase(ZusageStatus.OFFEN, "Offen")]
    [TestCase(ZusageStatus.ZUGESAGT, "Zugesagt")]
    [TestCase(ZusageStatus.ABGESAGT, "Abgesagt")]
    public void Jeder_Zusagestatus_traegt_seinen_deutschen_Klartext(ZusageStatus status, string erwartet) =>
        Assert.That(Zusagedarstellung.Text(status), Is.EqualTo(erwartet));

    /// Die Reihenfolge der Klappliste ist eine eigene Zusage (wortgleich zu
    /// ZUSAGE_STATUS_SORT): erst die Zusagen, dann die Offenen, die Absagen ans Ende - NICHT
    /// die Reihenfolge des Enums, die mit OFFEN beginnt.
    [Test]
    public void Die_Klappliste_stellt_die_Zusagen_voran_und_die_Absagen_ans_Ende() =>
        Assert.That(Zusagedarstellung.Alle,
            Is.EqualTo(new[] { ZusageStatus.ZUGESAGT, ZusageStatus.OFFEN, ZusageStatus.ABGESAGT }));
}
