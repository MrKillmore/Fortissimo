using Cronos;
using Fortissimo.Api.Common;
using Fortissimo.Shared.Zeitplaene;

namespace Fortissimo.Api.Tests.Zeitplan;

/// <summary>
/// Prüft das Wertobjekt <see cref="Takt"/>: Cron-Übersetzung, Klartextsatz und Prüfregeln.
/// </summary>
public class TaktTests
{
    private static readonly TimeOnly Sieben = new(7, 0);

    /// <summary>Jede Häufigkeit ergibt den erwarteten Cron-Ausdruck.</summary>
    [TestCase("taeglich", "0 7 * * *")]
    [TestCase("wochentage", "30 18 * * 1,4")]
    [TestCase("monatlich", "0 6 1 * *")]
    [TestCase("stunden", "0 */6 * * *")]
    public void Uebersetzt_in_Cron(string art, string erwartet)
    {
        var takt = art switch
        {
            "taeglich" => Takt.Taeglich(Sieben),
            "wochentage" => Takt.AnWochentagen(Wochentage.MONTAG | Wochentage.DONNERSTAG, new TimeOnly(18, 30)),
            "monatlich" => Takt.Monatlich(1, new TimeOnly(6, 0)),
            _ => Takt.AlleStunden(6),
        };

        Assert.That(takt.ZuCron(), Is.EqualTo(erwartet));
    }

    /// <summary>Der Satz in der Oberfläche ist normale Sprache.</summary>
    [TestCase("taeglich", "Jeden Tag um 7:00 Uhr")]
    [TestCase("wochentage", "Montags und donnerstags um 18:30 Uhr")]
    [TestCase("einTag", "Dienstags um 9:05 Uhr")]
    [TestCase("drei", "Montags, mittwochs und freitags um 7:00 Uhr")]
    [TestCase("monatlich", "Am 1. jedes Monats um 6:00 Uhr")]
    [TestCase("stunden", "Alle 6 Stunden (0:00, 6:00, 12:00, 18:00 Uhr)")]
    [TestCase("stunde", "Jede Stunde")]
    public void Beschreibt_in_Klartext(string art, string erwartet)
    {
        var takt = art switch
        {
            "taeglich" => Takt.Taeglich(Sieben),
            "wochentage" => Takt.AnWochentagen(Wochentage.MONTAG | Wochentage.DONNERSTAG, new TimeOnly(18, 30)),
            "einTag" => Takt.AnWochentagen(Wochentage.DIENSTAG, new TimeOnly(9, 5)),
            "drei" => Takt.AnWochentagen(Wochentage.MONTAG | Wochentage.MITTWOCH | Wochentage.FREITAG, Sieben),
            "monatlich" => Takt.Monatlich(1, new TimeOnly(6, 0)),
            "stunde" => Takt.AlleStunden(1),
            _ => Takt.AlleStunden(6),
        };

        Assert.That(TaktText.Beschreibe(takt), Is.EqualTo(erwartet));
    }

    /// <summary>Gültige Angaben werden nicht beanstandet.</summary>
    [Test]
    public void Gueltige_Takte_haben_keinen_Fehler()
    {
        foreach (var stunden in new[] { 1, 2, 3, 4, 6, 8, 12 })
            Assert.That(TaktPruefung.Fehler(Takt.AlleStunden(stunden)), Is.Null, $"{stunden} Stunden");
        Assert.That(TaktPruefung.Fehler(Takt.Monatlich(28, Sieben)), Is.Null);
        Assert.That(TaktPruefung.Fehler(Takt.Taeglich(new TimeOnly(23, 59))), Is.Null);
    }

    /// <summary>Ungültiges wird abgelehnt statt still korrigiert (Review Focus 3).</summary>
    [Test]
    public void Ungueltige_Takte_haben_einen_Fehler()
    {
        Assert.That(TaktPruefung.Fehler(Takt.AnWochentagen(Wochentage.KEIN, Sieben)), Is.Not.Null, "keine Wochentage");
        Assert.That(TaktPruefung.Fehler(Takt.Monatlich(0, Sieben)), Is.Not.Null, "Tag 0");
        Assert.That(TaktPruefung.Fehler(Takt.Monatlich(29, Sieben)), Is.Not.Null, "Tag 29");
        Assert.That(TaktPruefung.Fehler(Takt.AlleStunden(5)), Is.Not.Null, "5 Stunden");
        Assert.That(TaktPruefung.Fehler(Takt.AlleStunden(0)), Is.Not.Null, "0 Stunden");
        Assert.That(TaktPruefung.Fehler(Takt.AnWochentagen((Wochentage)128, Sieben)), Is.Not.Null, "unbekanntes Bit");
    }

    private static DateTime Utc(int j, int m, int t, int h, int min) => new(j, m, t, h, min, 0, DateTimeKind.Utc);

    private static DateTime? Naechster(Takt takt, DateTime jetztUtc) =>
        CronExpression.Parse(takt.ZuCron()).GetNextOccurrence(jetztUtc, Zeitzone.Berlin);

    /// <summary>Review Focus 1: In der Nacht der Umstellung auf Sommerzeit gibt es 02:30 nicht; der Lauf kommt trotzdem genau einmal.</summary>
    [Test]
    public void Taeglich_um_halb_drei_laeuft_am_Tag_der_Sommerzeit_genau_einmal()
    {
        var takt = Takt.Taeglich(new TimeOnly(2, 30));
        var erster = Naechster(takt, Utc(2026, 3, 28, 12, 0))!.Value;   // 29.3. 02:30 Berlin, Winterzeit = 01:30 UTC
        var zweiter = Naechster(takt, Utc(2026, 3, 29, 1, 30))!.Value;  // Umstellungstag selbst

        Assert.That(erster, Is.EqualTo(Utc(2026, 3, 29, 1, 30)).Or.EqualTo(Utc(2026, 3, 29, 1, 0)));
        Assert.That(zweiter.Date, Is.GreaterThanOrEqualTo(Utc(2026, 3, 29, 0, 0)));
        Assert.That(zweiter, Is.GreaterThan(Utc(2026, 3, 29, 1, 30)));
        Assert.That((zweiter - erster).TotalHours, Is.InRange(22, 26), "höchstens ein Lauf je Kalendertag");
    }

    /// <summary>Review Focus 2: Tag 28 im Februar und Tag 1 über den Jahreswechsel.</summary>
    [Test]
    public void Monatlich_trifft_Februar_und_Jahreswechsel()
    {
        Assert.That(Naechster(Takt.Monatlich(28, Sieben), Utc(2026, 2, 1, 0, 0)), Is.EqualTo(Utc(2026, 2, 28, 6, 0)));
        Assert.That(Naechster(Takt.Monatlich(1, Sieben), Utc(2026, 12, 15, 0, 0)), Is.EqualTo(Utc(2027, 1, 1, 6, 0)));
    }
}
