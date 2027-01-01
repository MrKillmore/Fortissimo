using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Demodaten;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Demodaten;

/// Der Demobestand muss zweierlei leisten: **in jedem Modul etwas zeigen** und
/// **reproduzierbar** sein.
///
/// Das erste, weil eine Vorfuehrung an der leeren Seite haengen bleibt, auf die man gerade
/// geklickt hat. Das zweite, weil ein Fehler, den jemand in der Demo sieht, nachstellbar
/// bleiben muss - und weil man in einer Vorfuehrung auf einen Namen zeigen koennen will,
/// den es beim naechsten Mal noch gibt.
public class DemobestandTests
{
    private Testdatenbank datenbank = null!;
    private FortissimoDbContext db = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("demobestand");

    [SetUp]
    public async Task Setup() => db = await datenbank.Zuruecksetzen();

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    [Test]
    public async Task Jedes_Modul_bekommt_etwas_zu_zeigen()
    {
        var bericht = await new Demobestand(db).Erzeuge(CancellationToken.None);

        Assert.Multiple(() =>
        {
            foreach (var (name, zahl) in bericht.Angelegt)
                Assert.That(zahl, Is.GreaterThan(0), $"{name} ist leer - die Demo hätte dort nichts zu zeigen");
        });
    }

    /// Die Mindestbesetzung an der Terminart ist nur eine **Vorlage**; gerechnet wird mit
    /// der am Termin. Der erste Demobestand hatte sie nur an den Terminarten - in der
    /// Besetzungsübersicht blieb die Spalte „Min." dann leer und keine Zeile wurde je als
    /// unterbesetzt angezeigt. Genau das ist der Block, den eine Vorführung zeigen will.
    [Test]
    public async Task Die_Mindestbesetzung_steht_auch_an_den_Terminen()
    {
        await new Demobestand(db).Erzeuge(CancellationToken.None);

        var termineMitVortragsart = await db.Termine
            .CountAsync(t => t.Terminart.VortragsartId != null);
        var termineMitMindestbesetzung = await db.TerminMindestbesetzungen
            .Select(m => m.TerminId).Distinct().CountAsync();

        Assert.That(termineMitMindestbesetzung, Is.EqualTo(termineMitVortragsart),
            "jeder Termin mit Vortragsart braucht die Mindestbesetzung seiner Terminart");
    }

    /// Zweimal derselbe Bestand - der Zufall hat einen festen Startwert.
    [Test]
    public async Task Zwei_Laeufe_ergeben_denselben_Verein()
    {
        await new Demobestand(db).Erzeuge(CancellationToken.None);
        var ersteNamen = await db.Mitglieder.OrderBy(m => m.Mitgliedsnummer)
            .Select(m => m.Vorname + " " + m.Nachname).ToListAsync();

        db = await datenbank.Zuruecksetzen();
        await new Demobestand(db).Erzeuge(CancellationToken.None);
        var zweiteNamen = await db.Mitglieder.OrderBy(m => m.Mitgliedsnummer)
            .Select(m => m.Vorname + " " + m.Nachname).ToListAsync();

        Assert.That(zweiteNamen, Is.EqualTo(ersteNamen));
    }

    /// Ein Verein besteht nicht aus lauter gleichen Leuten. Ohne Mischung zeigen die
    /// Vorauswahl-Schalter auf `/mitglieder` überall dieselbe Zahl, und die Statistik
    /// hätte weder Altersstruktur noch Ausgetretene.
    [Test]
    public async Task Der_Verein_hat_eine_Mischung_statt_lauter_gleicher_Mitglieder()
    {
        await new Demobestand(db).Erzeuge(CancellationToken.None);

        var status = await db.Mitglieder.Select(m => m.Mitgliedsstatus.Wert).Distinct().ToListAsync();
        var register = await db.Mitglieder.Where(m => m.RegisterId != null)
            .Select(m => m.Register!.Wert).Distinct().ToListAsync();
        var zusagen = await db.TerminZusagen.Select(z => z.Status).Distinct().ToListAsync();

        Assert.Multiple(() =>
        {
            Assert.That(status, Has.Count.GreaterThanOrEqualTo(4), "aktiv, passiv, Ehrenmitglied, ausgetreten");
            Assert.That(register, Has.Count.EqualTo(4), "alle vier Register eines Spielmannszugs");
            Assert.That(zusagen, Has.Count.EqualTo(3), "zugesagt, abgesagt und offen - sonst zeigt die Zusageliste nur einen Fall");
        });
    }

    /// Vergangene und künftige Termine verhalten sich verschieden - sonst hätte weder die
    /// Anwesenheitsstatistik noch die Erinnerungsautomatik etwas zu zeigen.
    [Test]
    public async Task Vergangene_Termine_haben_Anwesenheit_kuenftige_offene_Zusagen()
    {
        await new Demobestand(db).Erzeuge(CancellationToken.None);
        var heute = DateTime.UtcNow.Date;

        var anwesenheitNurVergangen = await db.TerminAnwesenheiten
            .AllAsync(a => a.Termin.Datum < heute);
        var offeneKuenftig = await db.TerminZusagen
            .CountAsync(z => z.Status == Fortissimo.Shared.ZusageStatus.OFFEN && z.Termin.Datum >= heute);

        Assert.Multiple(() =>
        {
            Assert.That(anwesenheitNurVergangen, Is.True, "für einen künftigen Termin gibt es keine Anwesenheit");
            Assert.That(offeneKuenftig, Is.GreaterThan(0), "sonst hätte die Erinnerungsautomatik nichts zu tun");
        });
    }
}
