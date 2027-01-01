using Fortissimo.Api.Erinnerungen;

namespace Fortissimo.Api.Tests.Erinnerungen;

// Portiert aus erinnerungen/texte.spec.ts.
public class TexteTests
{
    private static readonly List<OffenerTermin> Offen =
    [
        new("abc-123", "Frühlingsfest Bremen", new DateTime(2026, 6, 14, 0, 0, 0, DateTimeKind.Utc), new DateTime(2026, 4, 30, 0, 0, 0, DateTimeKind.Utc)),
        new("def-456", "Umzug Vegesack", new DateTime(2026, 8, 2, 0, 0, 0, DateTimeKind.Utc), new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc)),
    ];

    [Test]
    public void Nennt_Name_und_Anzahl_im_Betreff() =>
        Assert.That(Texte.ZusageErinnerungText("Max Mustermann", Offen, "https://v.de").Betreff,
            Is.EqualTo("Max Mustermann: Rückmeldung fehlt zu 2 Terminen"));

    [Test]
    public void Formuliert_den_Betreff_bei_einem_einzelnen_Termin_im_Singular() =>
        Assert.That(Texte.ZusageErinnerungText("Max", Offen.Take(1).ToList(), "https://v.de").Betreff,
            Is.EqualTo("Max: Rückmeldung fehlt zu einem Termin"));

    [Test]
    public void Spricht_das_Mitglied_mit_Namen_an_nicht_mit_du()
    {
        // Dieselbe Mail geht bei einem Kind an die Erziehungsberechtigten - "von dir
        // fehlt noch" waere dort falsch adressiert.
        var text = Texte.ZusageErinnerungText("Max Mustermann", Offen, "https://v.de").Text;

        Assert.That(text, Does.Contain("Für Max Mustermann fehlt noch eine Rückmeldung"));
    }

    [Test]
    public void Listet_jeden_Termin_mit_Datum_und_Frist()
    {
        var text = Texte.ZusageErinnerungText("Max", Offen, "https://v.de").Text;

        Assert.That(text, Does.Contain("Frühlingsfest Bremen — 14.06.2026, Rückmeldung bis 30.04.2026"));
        Assert.That(text, Does.Contain("Umzug Vegesack — 02.08.2026, Rückmeldung bis 15.06.2026"));
    }

    [Test]
    public void Gibt_zu_jedem_Termin_einen_eigenen_Antwort_Link_mit_seiner_Kennung()
    {
        var text = Texte.ZusageErinnerungText("Max", Offen, "https://v.de").Text;

        Assert.That(text, Does.Contain("https://v.de/zusage/abc-123"));
        Assert.That(text, Does.Contain("https://v.de/zusage/def-456"));
    }

    [Test]
    public void Verlaesst_sich_auf_eine_bereits_normalisierte_Basis_Adresse_ohne_Schraegstrich()
    {
        // Das Trimmen eines Schlusspunkt-Schraegstrichs ist seit Common/Konfiguration.cs
        // (AppBasisUrl) Sache der Konfiguration, nicht mehr von Texte selbst - siehe
        // KonfigurationTests fuer die Stelle, die das jetzt tatsaechlich prueft.
        var text = Texte.ZusageErinnerungText("Max", Offen.Take(1).ToList(), "https://v.de").Text;

        Assert.That(text, Does.Contain("https://v.de/zusage/abc-123"));
        Assert.That(text, Does.Not.Contain("https://v.de//zusage"));
    }

    private static readonly BevorstehenderTermin Termin = new(
        "Frühlingsfest Bremen", new DateTime(2026, 6, 14, 0, 0, 0, DateTimeKind.Utc),
        "Vereinsheim", "09:30", "Marktplatz", "11:00");

    [Test]
    public void Nennt_Termin_und_Datum_im_Betreff() =>
        Assert.That(Texte.TerminErinnerungText(Termin).Betreff, Is.EqualTo("Erinnerung: Frühlingsfest Bremen am 14.06.2026"));

    [Test]
    public void Nennt_Treffpunkt_und_Auftrittsort_mit_Uhrzeit()
    {
        var text = Texte.TerminErinnerungText(Termin).Text;

        Assert.That(text, Does.Contain("Treffpunkt: Vereinsheim, 09:30 Uhr"));
        Assert.That(text, Does.Contain("Auftritt: Marktplatz, 11:00 Uhr"));
    }

    [Test]
    public void Laesst_fehlende_Angaben_weg_statt_Platzhalter_zu_schreiben()
    {
        var text = Texte.TerminErinnerungText(Termin with { Treffpunkt = null, TreffpunktUhrzeit = null }).Text;

        Assert.That(text, Does.Not.Contain("Treffpunkt"));
        Assert.That(text, Does.Contain("Auftritt: Marktplatz, 11:00 Uhr"));
    }

    [Test]
    public void Verlangt_keine_Antwort_der_Termin_ist_bereits_zugesagt()
    {
        var text = Texte.TerminErinnerungText(Termin).Text;

        Assert.That(text, Does.Contain("Erinnerung an einen zugesagten Termin:"));
        Assert.That(text, Does.Not.Contain("Rückmeldung"));
    }

    [Test]
    public void Vorabbenachrichtigung_nennt_Termin_und_Datum_im_Betreff() =>
        Assert.That(Texte.VorabbenachrichtigungText(Termin, null).Betreff, Is.EqualTo("Vorabinformation: Frühlingsfest Bremen am 14.06.2026"));

    [Test]
    public void Vorabbenachrichtigung_enthaelt_die_Termindetails_wie_die_Erinnerung()
    {
        var text = Texte.VorabbenachrichtigungText(Termin, null).Text;

        Assert.That(text, Does.Contain("Frühlingsfest Bremen, 14.06.2026"));
        Assert.That(text, Does.Contain("Treffpunkt: Vereinsheim, 09:30 Uhr"));
        Assert.That(text, Does.Contain("Auftritt: Marktplatz, 11:00 Uhr"));
    }

    [Test]
    public void Vorabbenachrichtigung_stellt_den_Vortext_voran()
    {
        var text = Texte.VorabbenachrichtigungText(Termin, "Bitte schon einmal vormerken.").Text;

        Assert.That(text, Does.StartWith("Bitte schon einmal vormerken.\n\nVorabinformation zu einem Termin:"));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Vorabbenachrichtigung_laesst_einen_leeren_Vortext_ganz_weg(string? vortext) =>
        Assert.That(Texte.VorabbenachrichtigungText(Termin, vortext).Text, Does.StartWith("Vorabinformation zu einem Termin:"));

    [Test]
    public void Vorabbenachrichtigung_hat_weder_Antwortlink_noch_Kalenderhinweis()
    {
        var text = Texte.VorabbenachrichtigungText(Termin, null).Text;

        Assert.That(text, Does.Not.Contain("/zusage/"));
        Assert.That(text, Does.Not.Contain("Kalendereintrag"));
        Assert.That(text, Does.Not.Contain("Rückmeldung"));
    }

    [Test]
    public void Vorabbenachrichtigung_laesst_fehlende_Orte_weg() =>
        Assert.That(Texte.VorabbenachrichtigungText(Termin with { Treffpunkt = null, TreffpunktUhrzeit = null, Auftrittsort = null, AuftrittsortUhrzeit = null }, null).Text,
            Does.Not.Contain("Treffpunkt").And.Not.Contain("Auftritt:"));
}
