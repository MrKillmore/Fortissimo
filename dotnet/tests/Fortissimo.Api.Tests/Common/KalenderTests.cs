using Fortissimo.Api.Common;
using Fortissimo.Data.Entitaeten;

namespace Fortissimo.Api.Tests.Common;

/// Portiert erinnerungen/kalender.spec.ts (siehe Kalender.cs fuer die Koordinationsnotiz
/// zur Herkunft dieser Datei: mein- und erinnerungen-Agent brauchen beide diese Logik,
/// entstanden aber in getrennten Worktrees ohne Sicht aufeinander). Deckt beide zuvor
/// parallel entstandenen Fassungen ab - deren Testfaelle waren wortgleich, nur die
/// Konstruktion des Testtermins unterschied sich je nach Parametertyp.
public class KalenderTests
{
    private static Termin NeuerTermin(
        string bezeichnung = "Frühlingsfest Bremen", string? auftrittsort = "Marktplatz",
        string? auftrittsortUhrzeit = "11:00", string? treffpunkt = "Vereinsheim",
        string? treffpunktUhrzeit = "09:30", int? dauerGesamtMinuten = 180) => new()
    {
        Id = 12, Bezeichnung = bezeichnung, Datum = new DateTime(2026, 6, 14, 0, 0, 0, DateTimeKind.Utc),
        Auftrittsort = auftrittsort, AuftrittsortUhrzeit = auftrittsortUhrzeit, Treffpunkt = treffpunkt,
        TreffpunktUhrzeit = treffpunktUhrzeit, DauerGesamtMinuten = dauerGesamtMinuten,
    };

    [Test]
    public void Erzeugt_einen_vollstaendigen_Kalendereintrag()
    {
        var ics = Kalender.ErzeugeIcs(NeuerTermin(), "Spielmannszug Musterstadt");

        Assert.That(ics, Does.Contain("BEGIN:VCALENDAR"));
        Assert.That(ics, Does.Contain("BEGIN:VEVENT"));
        Assert.That(ics, Does.Contain("END:VEVENT"));
        Assert.That(ics, Does.Contain("END:VCALENDAR"));
        Assert.That(ics, Does.Contain("SUMMARY:Frühlingsfest Bremen"));
    }

    [Test]
    public void Trennt_Zeilen_mit_CRLF_wie_es_der_Standard_verlangt()
    {
        var ics = Kalender.ErzeugeIcs(NeuerTermin(), "Verein");

        Assert.That(ics, Does.Contain("\r\n"));
        Assert.That(ics.Split("\r\n").Length, Is.GreaterThan(5));
        // Kein nacktes \n ausserhalb der CRLF-Paare:
        Assert.That(ics.Replace("\r\n", ""), Does.Not.Contain("\n"));
    }

    [Test]
    public void Nutzt_den_Treffpunkt_als_Beginn_weil_dort_der_Tag_fuer_die_Musiker_anfaengt()
    {
        var ics = Kalender.ErzeugeIcs(NeuerTermin(), "Verein");

        // 09:30 Ortszeit am 14.06.2026
        Assert.That(ics, Does.Match(@"DTSTART;TZID=Europe/Berlin:20260614T093000"));
    }

    [Test]
    public void Faellt_auf_die_Auftrittszeit_zurueck_wenn_kein_Treffpunkt_gesetzt_ist()
    {
        var ics = Kalender.ErzeugeIcs(NeuerTermin(treffpunktUhrzeit: null, treffpunkt: null), "Verein");

        Assert.That(ics, Does.Match(@"DTSTART;TZID=Europe/Berlin:20260614T110000"));
    }

    [Test]
    public void Macht_ohne_jede_Uhrzeit_einen_Ganztagestermin()
    {
        var ics = Kalender.ErzeugeIcs(
            NeuerTermin(treffpunktUhrzeit: null, treffpunkt: null, auftrittsortUhrzeit: null), "Verein");

        Assert.That(ics, Does.Contain("DTSTART;VALUE=DATE:20260614"));
        Assert.That(ics, Does.Not.Contain("DTSTART;TZID"));
    }

    [Test]
    public void Maskiert_Komma_Semikolon_und_Backslash_im_Text()
    {
        var ics = Kalender.ErzeugeIcs(NeuerTermin(bezeichnung: "Umzug, Teil 2; mit Pause \\ Rest"), "Verein");

        // Alle vier Sonderzeichen einzeln nachgewiesen - das Semikolon war zuvor
        // unmaskiert im TS-Original (siehe kalender.spec.ts-Kommentar dort).
        Assert.That(ics, Does.Contain("SUMMARY:Umzug\\, Teil 2\\; mit Pause \\\\ Rest"));
    }

    [Test]
    public void Maskiert_ein_Semikolon_wirklich_statt_es_gegen_sich_selbst_zu_tauschen()
    {
        var ics = Kalender.ErzeugeIcs(NeuerTermin(bezeichnung: "A;B"), "Verein");

        Assert.That(ics, Does.Contain("SUMMARY:A\\;B"));
        Assert.That(ics, Does.Not.Contain("SUMMARY:A;B"));
    }

    [Test]
    public void Macht_aus_einem_Zeilenumbruch_im_Text_die_Escape_Folge()
    {
        var termin = NeuerTermin();
        termin.Auftrittsort = "Markt\nBremen";
        var ics = Kalender.ErzeugeIcs(termin, "Verein");

        Assert.That(ics, Does.Contain("\\nBremen"));
    }

    [Test]
    public void Vergibt_je_Termin_eine_stabile_Kennung_damit_ein_zweiter_Import_aktualisiert_statt_verdoppelt()
    {
        var termin = NeuerTermin();
        var a = Kalender.ErzeugeIcs(termin, "Verein");
        var b = Kalender.ErzeugeIcs(termin, "Verein");

        string? Uid(string s) => s.Split("\r\n").FirstOrDefault(z => z.StartsWith("UID:"));
        Assert.That(Uid(a), Is.EqualTo(Uid(b)));
        Assert.That(Uid(a), Does.Contain("termin-12"));
    }
}
