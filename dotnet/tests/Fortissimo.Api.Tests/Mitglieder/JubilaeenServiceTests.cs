using Fortissimo.Api.Mitglieder;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Mitglieder;

/// <summary>
/// Prüft, welche Vereinsjubiläen (5, 10, 25, 50 Jahre) die Liste für das laufende und das nächste Jahr zeigt.
/// </summary>
public class JubilaeenServiceTests
{
    private static readonly DateTime Heute = new(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);

    private Testdatenbank datenbank = null!;
    private FortissimoDbContext db = null!;
    private JubilaeenService service = null!;
    private int aktivId;
    private int passivId;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("jubilaeen");

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        var status = await db.StammdatenWerte.Where(w => w.Kategorie.Key == "mitgliedsstatus").ToListAsync();
        aktivId = status.Single(w => w.Wert == "aktiv").Id;
        passivId = status.Single(w => w.Wert == "passiv").Id;
        service = new JubilaeenService(db);
    }

    private async Task Mitglied(string name, DateTime? eintritt, int? statusId = null, DateTime? austritt = null)
    {
        db.Mitglieder.Add(new Mitglied
        {
            Vorname = "V", Nachname = name, MitgliedsstatusId = statusId ?? aktivId,
            Eintrittsdatum = eintritt is { } e ? DateTime.SpecifyKind(e, DateTimeKind.Utc) : null,
            Austrittsdatum = austritt is { } a ? DateTime.SpecifyKind(a, DateTimeKind.Utc) : null,
        });
        await db.SaveChangesAsync();
    }

    /// <summary>Verifies that the list follows the years stored in the club data.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [Test]
    public async Task Die_eingestellten_Jahre_gelten_statt_der_Vorgabe()
    {
        db.Vereinsdaten.Add(new Fortissimo.Data.Entitaeten.Vereinsdaten { Name = "Zug", AktualisiertAm = DateTime.UtcNow, Jubilaeumsjahre = [15] });
        await db.SaveChangesAsync();
        await Mitglied("A", new DateTime(2021, 3, 1));
        await Mitglied("F", new DateTime(2011, 2, 1));

        var liste = await service.Liste(Heute);

        Assert.That(liste.Select(j => (j.Nachname, j.Jahre)), Is.EqualTo(new[] { ("F", 15) }));
    }

    /// <summary>Gezählt wird nach Jahrgängen: 5, 10, 25 und 50 Jahre, im laufenden und im nächsten Jahr.</summary>
    [Test]
    public async Task Fuenf_Zehn_Fuenfundzwanzig_und_Fuenfzig_Jahre_im_laufenden_und_naechsten_Jahr()
    {
        await Mitglied("A", new DateTime(2021, 3, 1));   // 2026: 5
        await Mitglied("B", new DateTime(2016, 9, 1));   // 2026: 10
        await Mitglied("C", new DateTime(2002, 1, 1));   // 2027: 25
        await Mitglied("D", new DateTime(1976, 6, 1));   // 2026: 50
        await Mitglied("E", new DateTime(2020, 1, 1));   // 2026: 6, 2027: 7 -> nichts
        await Mitglied("F", new DateTime(2011, 2, 1));   // 2026: 15 -> nichts

        var liste = await service.Liste(Heute);

        // Nach Jahr, dann nach Tag im Jahr: A (März), D (Juni), B (September), dann 2027.
        Assert.That(liste.Select(j => $"{j.Nachname} {j.Jahr} {j.Jahre}"),
            Is.EqualTo(new[] { "A 2026 5", "D 2026 50", "B 2026 10", "C 2027 25" }));
    }

    /// <summary>Nur aktive Mitglieder ohne Austritt und mit Eintrittsdatum erscheinen.</summary>
    [Test]
    public async Task Passive_ausgetretene_und_ohne_Eintrittsdatum_fehlen()
    {
        await Mitglied("Aktiv", new DateTime(2021, 3, 1));
        await Mitglied("Passiv", new DateTime(2021, 3, 1), passivId);
        await Mitglied("Ausgetreten", new DateTime(2021, 3, 1), austritt: new DateTime(2025, 1, 1));
        await Mitglied("Ohne", null);

        Assert.That((await service.Liste(Heute)).Select(j => j.Nachname), Is.EqualTo(new[] { "Aktiv" }));
    }

    /// <summary>Innerhalb eines Jahres steht der frühere Eintrittstag oben.</summary>
    [Test]
    public async Task Sortiert_nach_Jahr_und_Tag_im_Jahr()
    {
        await Mitglied("Spaet", new DateTime(2021, 11, 20));
        await Mitglied("Frueh", new DateTime(2021, 1, 5));

        Assert.That((await service.Liste(Heute)).Select(j => j.Nachname), Is.EqualTo(new[] { "Frueh", "Spaet" }));
    }
}
