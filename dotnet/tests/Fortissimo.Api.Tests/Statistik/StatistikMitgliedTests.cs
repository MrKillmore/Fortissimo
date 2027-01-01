using Fortissimo.Api.Statistik;
using Fortissimo.Shared;
using Fortissimo.Shared.Statistik;

namespace Fortissimo.Api.Tests.Statistik;

/// Portiert backend/src/statistik/statistik-mitglied.spec.ts gegen die reine Funktion
/// StatistikMitglied.Berechnen.
public class StatistikMitgliedTests
{
    private static ZusageMitgliedStatistikEingabe Zusage(int terminId, ZusageStatus status, DateTime datum, TerminStatus terminStatus = TerminStatus.DURCHGEFUEHRT) =>
        new(terminId, status, terminStatus, datum);

    [Test]
    public void Misst_Zusagen_und_Teilnahmen_an_den_moeglichen_durchgefuehrten_Auftritten()
    {
        var zusagen = new List<ZusageMitgliedStatistikEingabe>
        {
            Zusage(1, ZusageStatus.ZUGESAGT, new DateTime(2025, 3, 1)),
            Zusage(2, ZusageStatus.ZUGESAGT, new DateTime(2025, 4, 1)),
            Zusage(3, ZusageStatus.ABGESAGT, new DateTime(2025, 5, 1)),
            Zusage(4, ZusageStatus.OFFEN, new DateTime(2025, 6, 1)),
        };
        // Bei Termin 1 anwesend, bei Termin 3 trotz Absage erschienen.
        var anwesenheiten = new HashSet<int> { 1, 3 };

        var result = StatistikMitglied.Berechnen(zusagen, anwesenheiten);

        Assert.That(result.Moeglich, Is.EqualTo(4));
        Assert.That(result.Zugesagt, Is.EqualTo(2));
        Assert.That(result.Abgesagt, Is.EqualTo(1));
        Assert.That(result.Offen, Is.EqualTo(1));
        Assert.That(result.Teilgenommen, Is.EqualTo(2));
        Assert.That(result.ZusageQuote, Is.EqualTo(2.0 / 4).Within(1e-9));
        Assert.That(result.TeilnahmeQuote, Is.EqualTo(2.0 / 4).Within(1e-9));
        // Termin 2: zugesagt, aber nicht erschienen.
        Assert.That(result.NichtErschienen, Is.EqualTo(1));
    }

    [Test]
    public void Liefert_Quoten_null_wenn_es_keine_moeglichen_Auftritte_gibt()
    {
        var result = StatistikMitglied.Berechnen([], new HashSet<int>());

        Assert.That(result.Moeglich, Is.EqualTo(0));
        Assert.That(result.ZusageQuote, Is.Null);
        Assert.That(result.TeilnahmeQuote, Is.Null);
    }

    [Test]
    public void Schluesselt_moeglich_zugesagt_und_teilgenommen_nach_Jahren_auf_aufsteigend_sortiert()
    {
        var zusagen = new List<ZusageMitgliedStatistikEingabe>
        {
            Zusage(1, ZusageStatus.ZUGESAGT, new DateTime(2024, 6, 1)),
            Zusage(2, ZusageStatus.ABGESAGT, new DateTime(2023, 6, 1)),
            Zusage(3, ZusageStatus.ZUGESAGT, new DateTime(2024, 8, 1)),
        };
        var anwesenheiten = new HashSet<int> { 3 };

        var result = StatistikMitglied.Berechnen(zusagen, anwesenheiten);

        Assert.That(result.JeJahr, Is.EqualTo(new List<JahresZusageEintrag>
        {
            new(2023, 1, 0, 0),
            new(2024, 2, 2, 1),
        }));
    }

    [Test]
    public void Mitglied_zaehlt_bestaetigte_nicht()
    {
        var result = StatistikMitglied.Berechnen(
            [Zusage(1, ZusageStatus.ZUGESAGT, new DateTime(2026, 1, 1), TerminStatus.BESTAETIGT)], new HashSet<int>());

        Assert.That(result.Moeglich, Is.EqualTo(0));
        Assert.That(result.JeJahr, Is.Empty);
    }
}
