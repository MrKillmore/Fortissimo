using Fortissimo.Web.Common;

namespace Fortissimo.Web.Tests.Bausteine;

public class AnzeigeTests
{
    /// Ein Kalenderdatum steht als UTC-Mitternacht in der Datenbank und wird unveraendert
    /// formatiert - genau wie Datumsformat.Tagesdatum im Backend.
    [Test]
    public void Formatiert_ein_Kalenderdatum_ohne_Umrechnung()
    {
        var datum = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.That(Anzeige.Tagesdatum(datum), Is.EqualTo("01.06.2026"));
    }

    /// Auch am Jahreswechsel, wo ein Fehler um einen Tag zusaetzlich das Jahr verschoebe.
    [Test]
    public void Formatiert_den_Jahreswechsel_ohne_Umrechnung()
    {
        var datum = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.That(Anzeige.Tagesdatum(datum), Is.EqualTo("01.01.2026"));
    }

    [Test]
    public void Schreibt_den_Wochentag_deutsch_aus()
    {
        var datum = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.That(Anzeige.TagesdatumLang(datum), Is.EqualTo("Montag, 01.06.2026"));
    }

    /// Die Kurzform fuer die Terminkarte des Mitgliederbereichs: Wochentag abgekuerzt,
    /// aber vorhanden - nach ihm planen die Leute. **Ohne Punkt hinter dem Kuerzel**, wie
    /// bei `Monat` und `WochentagKurz`; .NET liefert je nach Kultur-Daten "Mo" oder "Mo.",
    /// und der `TrimEnd` in `WochentagKurz` faengt beides ab.
    [Test]
    public void Kuerzt_den_Wochentag_ohne_Punkt_ab()
    {
        var datum = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.That(Anzeige.TagesdatumKurz(datum), Is.EqualTo("Mo, 01.06.2026"));
    }

    [Test]
    public void Zerlegt_das_Datum_fuer_den_Datumsblock()
    {
        var datum = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.That(Anzeige.Tag(datum), Is.EqualTo("01"));
        Assert.That(Anzeige.Monat(datum), Is.EqualTo("Jun"));
    }

    /// Ein Zeitstempel dagegen wird umgerechnet: 30.06. um 23:00 UTC ist in Berlin bereits
    /// der 1. Juli (Sommerzeit, UTC+2).
    [Test]
    public void Rechnet_einen_Zeitstempel_nach_Berlin_um()
    {
        var utc = new DateTime(2026, 6, 30, 23, 0, 0, DateTimeKind.Utc);
        Assert.That(Anzeige.Zeitpunkt(utc), Is.EqualTo("01.07.2026"));
    }

    /// Und im Winter mit einer Stunde Verschiebung - eine feste Verschiebung waere falsch.
    [Test]
    public void Beachtet_beim_Zeitstempel_die_Winterzeit()
    {
        var utc = new DateTime(2026, 1, 31, 23, 30, 0, DateTimeKind.Utc);
        Assert.That(Anzeige.Zeitpunkt(utc), Is.EqualTo("01.02.2026"));
    }

    /// Ein von Hand gebauter Wert traegt haeufig Kind=Unspecified, meint aber denselben
    /// UTC-Zeitpunkt - wie Zeitzone.NachBerlin im Backend.
    [Test]
    public void Behandelt_einen_Wert_ohne_Kind_als_UTC()
    {
        var ohneKind = new DateTime(2026, 6, 30, 23, 0, 0, DateTimeKind.Unspecified);
        Assert.That(Anzeige.Zeitpunkt(ohneKind), Is.EqualTo("01.07.2026"));
    }

    /// Der Betrag muss deutsch formatiert sein, unabhaengig von der Spracheinstellung des
    /// Systems: Program.cs setzt zwar CultureInfo.DefaultThreadCurrentCulture auf de-DE,
    /// aber Program.cs laeuft im Test nicht - eine Formatierung ueber die Umgebungskultur
    /// waere hier gruen und auf einem englischen Entwicklungsrechner trotzdem falsch.
    [TestCase(0, "0,00 €")]
    [TestCase(1250, "12,50 €")]
    [TestCase(123456789, "1.234.567,89 €")]
    public void Euro_formatiert_deutsch(int cent, string erwartet)
    {
        Assert.That(Anzeige.Euro(cent), Is.EqualTo(erwartet));
    }

    [Test]
    public void EuroOderStrich_zeigt_bei_null_einen_Strich()
    {
        Assert.That(Anzeige.EuroOderStrich(null), Is.EqualTo("–"));
        Assert.That(Anzeige.EuroOderStrich(500), Is.EqualTo("5,00 €"));
    }
}
