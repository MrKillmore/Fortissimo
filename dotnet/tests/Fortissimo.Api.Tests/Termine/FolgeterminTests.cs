using Fortissimo.Shared.Termine;

namespace Fortissimo.Api.Tests.Termine;

/// Die Datumsregel hinter „Termin ins nächste Jahr kopieren" (Nutzer am 2026-10-03):
/// **gleicher Wochentag, nicht gleicher Kalendertag.**
///
/// Eine reine Funktion ohne Datenbank und ohne Oberfläche - deshalb hier mit konkreten
/// Kalenderdaten geprüft statt mit nachgerechneten Ausdrücken. Ein Test, der die Regel
/// noch einmal implementiert, um sein Sollergebnis auszurechnen, prüft nur sich selbst.
public class FolgeterminTests
{
    private static DateTime Tag(int jahr, int monat, int tag) => new(jahr, monat, tag, 0, 0, 0, DateTimeKind.Utc);

    /// Der Fall aus der Absprache: Sonntag, 14.06.2026. Ein Jahr später wäre der 14.06.
    /// ein **Montag** - die Regel geht deshalb einen Tag zurück auf Sonntag, den 13.06.
    [Test]
    public void Ein_Sonntagstermin_bleibt_ein_Sonntagstermin()
    {
        var neu = Folgetermin.ImNaechstenJahr(Tag(2026, 6, 14));

        Assert.Multiple(() =>
        {
            Assert.That(neu, Is.EqualTo(Tag(2027, 6, 13)));
            Assert.That(neu.DayOfWeek, Is.EqualTo(DayOfWeek.Sunday));
        });
    }

    /// Und die Gegenrichtung: Hier liegt der gleiche Wochentag **nach** dem Jahrestag.
    /// 01.08.2026 ist ein Samstag; der 01.08.2027 ein Sonntag, der nächste Samstag also
    /// der 31.07. davor. Ohne diesen Fall bliebe eine Regel grün, die immer nur vorwärts
    /// oder immer nur rückwärts rechnet.
    [TestCase(2026, 8, 1, 2027, 7, 31, DayOfWeek.Saturday)]
    [TestCase(2026, 3, 2, 2027, 3, 1, DayOfWeek.Monday)]
    [TestCase(2026, 12, 31, 2027, 12, 30, DayOfWeek.Thursday)]
    public void Der_Wochentag_bleibt_erhalten(int j1, int m1, int t1, int j2, int m2, int t2, DayOfWeek wochentag)
    {
        var neu = Folgetermin.ImNaechstenJahr(Tag(j1, m1, t1));

        Assert.Multiple(() =>
        {
            Assert.That(neu, Is.EqualTo(Tag(j2, m2, t2)));
            Assert.That(neu.DayOfWeek, Is.EqualTo(wochentag));
        });
    }

    /// **Der Versatz bleibt klein.** Die Regel darf nie mehr als drei Tage vom Jahrestag
    /// abweichen - sonst landete ein Junitermin im Juli. Geprüft über ein ganzes Jahr,
    /// damit kein einzelner Tag durchrutscht.
    [Test]
    public void Kein_Datum_weicht_mehr_als_drei_Tage_vom_Jahrestag_ab()
    {
        var tag = Tag(2026, 1, 1);
        var ausreisser = new List<string>();

        while (tag.Year == 2026)
        {
            var neu = Folgetermin.ImNaechstenJahr(tag);
            var abstand = Math.Abs((neu - tag.AddYears(1)).TotalDays);
            if (abstand > 3 || neu.DayOfWeek != tag.DayOfWeek)
                ausreisser.Add($"{tag:dd.MM.yyyy} ({tag.DayOfWeek}) -> {neu:dd.MM.yyyy} ({neu.DayOfWeek})");
            tag = tag.AddDays(1);
        }

        Assert.That(ausreisser, Is.Empty);
    }

    /// Der 29. Februar braucht keinen Sonderfall, darf aber auch nicht werfen: 2028 ist ein
    /// Schaltjahr, 2029 keines. `AddYears` legt den Tag auf den 28.02.2029 (Mittwoch), und
    /// weil der 29.02.2028 ein Dienstag war, geht die Regel einen Tag zurück.
    [Test]
    public void Der_neunundzwanzigste_Februar_kommt_ohne_Sonderfall_aus()
    {
        var neu = Folgetermin.ImNaechstenJahr(Tag(2028, 2, 29));

        Assert.Multiple(() =>
        {
            Assert.That(Tag(2028, 2, 29).DayOfWeek, Is.EqualTo(DayOfWeek.Tuesday), "Ausgangslage");
            Assert.That(neu.DayOfWeek, Is.EqualTo(DayOfWeek.Tuesday));
            Assert.That(neu, Is.EqualTo(Tag(2029, 2, 27)));
        });
    }

    /// Die Tageszeit bleibt unangetastet. Termine tragen UTC-Mitternacht; ginge dabei etwas
    /// verloren oder käme etwas hinzu, verschöbe sich das angezeigte Datum um einen Tag.
    [Test]
    public void Die_Tageszeit_und_die_Zeitart_bleiben_erhalten()
    {
        var neu = Folgetermin.ImNaechstenJahr(Tag(2026, 6, 14));

        Assert.Multiple(() =>
        {
            Assert.That(neu.TimeOfDay, Is.EqualTo(TimeSpan.Zero));
            Assert.That(neu.Kind, Is.EqualTo(DateTimeKind.Utc));
        });
    }
}
