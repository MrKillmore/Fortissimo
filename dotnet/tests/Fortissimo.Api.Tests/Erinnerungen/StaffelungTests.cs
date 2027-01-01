using Fortissimo.Api.Erinnerungen;

namespace Fortissimo.Api.Tests.Erinnerungen;

// Reine Zeitspannen-Arithmetik auf bereits berechneten Zeitpunkten - keine Zeitzonen-Fragen
// hier (die stecken in Antwortfrist.Ende, das den fristEnde-Wert liefert, siehe
// AntwortfristTests und ErinnerungenServiceTests fuer die Berlin-Regressionen).
public class StaffelungTests
{
    private static readonly DateTime Jetzt = new(2026, 8, 28, 7, 0, 0, DateTimeKind.Utc);

    private static readonly Staffelungswerte Vorgabe = Staffelungswerte.Vorgabe;

    private static DateTime InTagen(int tage)
    {
        var d = Jetzt.AddDays(tage);
        return new DateTime(d.Year, d.Month, d.Day, 23, 59, 59, 999, DateTimeKind.Utc);
    }

    // --- ErinnerungsabstandTage ---

    [Test]
    public void Mahnt_bei_mehr_als_90_Tagen_Rest_woechentlich()
    {
        Assert.That(Staffelung.ErinnerungsabstandTage(InTagen(200), Jetzt, Vorgabe), Is.EqualTo(7));
        Assert.That(Staffelung.ErinnerungsabstandTage(InTagen(91), Jetzt, Vorgabe), Is.EqualTo(7));
    }

    [Test]
    public void Mahnt_zwischen_31_und_90_Tagen_alle_drei_Tage()
    {
        Assert.That(Staffelung.ErinnerungsabstandTage(InTagen(90), Jetzt, Vorgabe), Is.EqualTo(3));
        Assert.That(Staffelung.ErinnerungsabstandTage(InTagen(31), Jetzt, Vorgabe), Is.EqualTo(3));
    }

    [Test]
    public void Mahnt_im_letzten_Monat_taeglich()
    {
        Assert.That(Staffelung.ErinnerungsabstandTage(InTagen(30), Jetzt, Vorgabe), Is.EqualTo(1));
        Assert.That(Staffelung.ErinnerungsabstandTage(InTagen(0), Jetzt, Vorgabe), Is.EqualTo(1));
    }

    [Test]
    public void Eigene_Werte_und_Grenzen_gelten()
    {
        var eigene = new Staffelungswerte(AbstandWeit: 14, AbstandMittel: 5, AbstandNah: 2, GrenzeOben: 60, GrenzeUnten: 20);

        Assert.That(Staffelung.ErinnerungsabstandTage(InTagen(61), Jetzt, eigene), Is.EqualTo(14));
        Assert.That(Staffelung.ErinnerungsabstandTage(InTagen(60), Jetzt, eigene), Is.EqualTo(5));
        Assert.That(Staffelung.ErinnerungsabstandTage(InTagen(21), Jetzt, eigene), Is.EqualTo(5));
        Assert.That(Staffelung.ErinnerungsabstandTage(InTagen(20), Jetzt, eigene), Is.EqualTo(2));
    }

    [Test]
    public void Vorgabe_nennt_sieben_drei_und_einen_Tag_bei_den_Grenzen_90_und_30() =>
        Assert.That(Vorgabe, Is.EqualTo(new Staffelungswerte(7, 3, 1, 90, 30)));

    [Test]
    public void Aus_liest_die_Werte_nach_Kennung()
    {
        var werte = new Dictionary<string, int>
        {
            [ErinnerungenLauf.OptionAbstandWeit] = 10,
            [ErinnerungenLauf.OptionAbstandMittel] = 4,
            [ErinnerungenLauf.OptionAbstandNah] = 2,
            [ErinnerungenLauf.OptionGrenzeOben] = 80,
            [ErinnerungenLauf.OptionGrenzeUnten] = 25,
        };

        Assert.That(Staffelungswerte.Aus(werte), Is.EqualTo(new Staffelungswerte(10, 4, 2, 80, 25)));
    }

    [Test]
    public void Die_Vorgaben_der_Optionen_sind_die_Vorgabe_der_Staffelung()
    {
        var vorgaben = ErinnerungenLauf.Optionen.ToDictionary(o => o.Schluessel, o => o.Vorgabe);

        Assert.That(Staffelungswerte.Aus(vorgaben), Is.EqualTo(Vorgabe));
        Assert.That(vorgaben[ErinnerungenLauf.OptionErinnerungVorTermin], Is.EqualTo(1), "die Terminerinnerung ist ab Werk an");
    }

    // --- ErinnerungFaellig ---

    [Test]
    public void Mahnt_nach_Ablauf_der_Frist_nicht_mehr()
    {
        var gestern = Jetzt.AddDays(-1);
        var gesternEnde = new DateTime(gestern.Year, gestern.Month, gestern.Day, 23, 59, 59, 999, DateTimeKind.Utc);

        Assert.That(Staffelung.ErinnerungFaellig(gesternEnde, null, Jetzt, Vorgabe), Is.False);
    }

    [Test]
    public void Mahnt_am_Fristtag_selbst_noch() =>
        Assert.That(Staffelung.ErinnerungFaellig(InTagen(0), null, Jetzt, Vorgabe), Is.True);

    [Test]
    public void Mahnt_sofort_wenn_noch_nie_gemahnt_wurde() =>
        Assert.That(Staffelung.ErinnerungFaellig(InTagen(300), null, Jetzt, Vorgabe), Is.True);

    [Test]
    public void Wartet_den_Abstand_ab_bevor_erneut_gemahnt_wird()
    {
        Assert.That(Staffelung.ErinnerungFaellig(InTagen(300), Jetzt.AddDays(-6), Jetzt, Vorgabe), Is.False);
        Assert.That(Staffelung.ErinnerungFaellig(InTagen(300), Jetzt.AddDays(-7), Jetzt, Vorgabe), Is.True);
    }

    [Test]
    public void Mahnt_im_letzten_Monat_jeden_Tag()
    {
        Assert.That(Staffelung.ErinnerungFaellig(InTagen(10), Jetzt.AddDays(-1), Jetzt, Vorgabe), Is.True);
        // Mit derselben Vorgeschichte, aber ferner Frist, waere es noch zu frueh:
        Assert.That(Staffelung.ErinnerungFaellig(InTagen(300), Jetzt.AddDays(-1), Jetzt, Vorgabe), Is.False);
    }

    /// <summary>Die Datenbank vermerkt den Versand erst Sekunden nach dem Laufbeginn; der nächste Tag darf dadurch nicht ausfallen.</summary>
    [Test]
    public void Mahnt_am_naechsten_Kalendertag_auch_wenn_der_Versand_Sekunden_nach_Laufbeginn_vermerkt_wurde()
    {
        var gestern = Jetzt.AddDays(-1).AddSeconds(1);

        Assert.That(Staffelung.ErinnerungFaellig(InTagen(10), gestern, Jetzt, Vorgabe), Is.True);
        Assert.That(Staffelung.ErinnerungFaellig(InTagen(300), Jetzt.AddDays(-7).AddSeconds(1), Jetzt, Vorgabe), Is.True);
    }

    [Test]
    public void Mahnt_nicht_zweimal_am_selben_Tag()
    {
        var heuteFrueh = new DateTime(2026, 8, 28, 6, 0, 0, DateTimeKind.Utc);

        Assert.That(Staffelung.ErinnerungFaellig(InTagen(10), heuteFrueh, Jetzt, Vorgabe), Is.False);
    }

    [Test]
    public void Ueber_den_Jahreswechsel_stimmen_Abstand_und_Faelligkeit()
    {
        // Frist am 22.01.2027 (Tagesende); die letzte Erinnerung ging am 29.12.2026 raus.
        var frist = new DateTime(2027, 1, 22, 23, 59, 59, 999, DateTimeKind.Utc);
        var letzte = new DateTime(2026, 12, 29, 7, 0, 0, DateTimeKind.Utc);
        var am30 = new DateTime(2026, 12, 30, 7, 0, 0, DateTimeKind.Utc);
        var am31 = new DateTime(2026, 12, 31, 7, 0, 0, DateTimeKind.Utc);
        var am1 = new DateTime(2027, 1, 1, 7, 0, 0, DateTimeKind.Utc);
        var eintaegig = Vorgabe with { AbstandMittel = 2 };

        Assert.That(Staffelung.ErinnerungsabstandTage(frist, am31, Vorgabe), Is.EqualTo(1), "22 Tage Rest, über den Jahreswechsel gezählt");
        Assert.That(Staffelung.ErinnerungFaellig(frist, letzte, am30, Vorgabe), Is.True, "täglich im letzten Monat");
        Assert.That(Staffelung.ErinnerungFaellig(frist, letzte, am30, eintaegig with { GrenzeUnten = 10 }), Is.False, "Abstand 2 Tage, erst einen vergangen");
        Assert.That(Staffelung.ErinnerungFaellig(frist, letzte, am31, eintaegig with { GrenzeUnten = 10 }), Is.True);
        Assert.That(Staffelung.ErinnerungFaellig(frist, am31, am1, Vorgabe), Is.True, "Neujahr nach dem 31.12.");
    }
}
