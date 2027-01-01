using Fortissimo.Api.Termine;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Termine;

/// <summary>
/// Prüft, welche vergangenen Termine als „nicht abgeschlossen“ auffallen.
/// </summary>
public class TerminPruefungServiceTests
{
    private static readonly DateTime Heute = new(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);

    private Testdatenbank datenbank = null!;
    private FortissimoDbContext db = null!;
    private TerminPruefungService service = null!;
    private int terminartId;
    private int mitgliedId;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("terminpruefung");

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        var art = new Terminart { Wert = "Umzug" };
        db.Terminarten.Add(art);
        var statusId = (await db.StammdatenWerte.Where(w => w.Kategorie.Key == "mitgliedsstatus").FirstAsync()).Id;
        var mitglied = new Mitglied { Vorname = "Zora", Nachname = "Zett", MitgliedsstatusId = statusId };
        db.Mitglieder.Add(mitglied);
        await db.SaveChangesAsync();
        terminartId = art.Id;
        mitgliedId = mitglied.Id;
        service = new TerminPruefungService(db);
    }

    private async Task<Termin> Termin(DateTime datum, TerminStatus status, int? preisCent = null,
        bool anwesenheit = false, RechnungStatus? rechnung = null)
    {
        var t = new Termin
        {
            Bezeichnung = "T", Datum = DateTime.SpecifyKind(datum, DateTimeKind.Utc), TerminartId = terminartId,
            Status = status, PreisCent = preisCent,
        };
        db.Termine.Add(t);
        await db.SaveChangesAsync();
        if (anwesenheit) db.TerminAnwesenheiten.Add(new TerminAnwesenheit { TerminId = t.Id, MitgliedId = mitgliedId });
        if (rechnung is { } r)
            db.Rechnungen.Add(new Rechnung { TerminId = t.Id, BruttoCent = 100, SteuersatzProzent = 7, SteuerbetragCent = 7, Status = r });
        await db.SaveChangesAsync();
        return t;
    }

    /// <summary>Ein vergangener, noch nicht durchgeführter Termin fällt mit offenem Status auf.</summary>
    [TestCase(TerminStatus.ANGEFRAGT)]
    [TestCase(TerminStatus.VERFUEGBARKEIT_WIRD_GEKLAERT)]
    [TestCase(TerminStatus.BESTAETIGT)]
    public async Task Ein_vergangener_Termin_mit_offenem_Status_faellt_auf(TerminStatus status)
    {
        await Termin(new DateTime(2026, 5, 1), status);

        var liste = await service.Liste(Heute);

        Assert.That(liste.Single().StatusOffen, Is.True);
    }

    /// <summary>Ein durchgeführter Termin ohne Anwesenheiten fällt auf, mit Anwesenheit nicht.</summary>
    [Test]
    public async Task Durchgefuehrt_ohne_Anwesenheit_faellt_auf_mit_Anwesenheit_nicht()
    {
        var ohne = await Termin(new DateTime(2026, 5, 1), TerminStatus.DURCHGEFUEHRT);
        await Termin(new DateTime(2026, 5, 2), TerminStatus.DURCHGEFUEHRT, anwesenheit: true);

        var liste = await service.Liste(Heute);

        Assert.That(liste.Select(d => d.Id), Is.EqualTo(new[] { ohne.Id }));
        Assert.That(liste.Single().OhneAnwesenheit, Is.True);
    }

    /// <summary>Ein Termin mit Preis braucht eine Rechnung, und die muss bezahlt oder storniert sein.</summary>
    [Test]
    public async Task Rechnung_fehlt_oder_ist_offen_faellt_auf_bezahlt_und_storniert_nicht()
    {
        var fehlt = await Termin(new DateTime(2026, 5, 1), TerminStatus.DURCHGEFUEHRT, 10000, anwesenheit: true);
        var offen = await Termin(new DateTime(2026, 5, 2), TerminStatus.DURCHGEFUEHRT, 10000, true, RechnungStatus.OFFEN);
        await Termin(new DateTime(2026, 5, 3), TerminStatus.DURCHGEFUEHRT, 10000, true, RechnungStatus.BEZAHLT);
        await Termin(new DateTime(2026, 5, 4), TerminStatus.DURCHGEFUEHRT, 10000, true, RechnungStatus.STORNIERT);

        var liste = await service.Liste(Heute);

        Assert.Multiple(() =>
        {
            Assert.That(liste, Has.Count.EqualTo(2));
            Assert.That(liste.Single(d => d.Id == fehlt.Id).RechnungFehlt, Is.True);
            Assert.That(liste.Single(d => d.Id == offen.Id).RechnungOffen, Is.True);
        });
    }

    /// <summary>Ohne Preis (oder mit Preis 0) braucht ein Termin keine Rechnung.</summary>
    [TestCase(null)]
    [TestCase(0)]
    public async Task Ohne_Preis_keine_Rechnung_noetig(int? preis)
    {
        await Termin(new DateTime(2026, 5, 1), TerminStatus.DURCHGEFUEHRT, preis, anwesenheit: true);

        Assert.That(await service.Liste(Heute), Is.Empty);
    }

    /// <summary>Stornierte, abgeschlossene, zukünftige und heutige Termine fallen nie auf.</summary>
    [Test]
    public async Task Storniert_abgeschlossen_und_Zukunft_fallen_nicht_auf()
    {
        await Termin(new DateTime(2026, 5, 1), TerminStatus.STORNIERT);
        await Termin(new DateTime(2026, 5, 2), TerminStatus.ABGESCHLOSSEN);
        await Termin(new DateTime(2026, 12, 1), TerminStatus.BESTAETIGT);
        await Termin(new DateTime(2026, 11, 1), TerminStatus.BESTAETIGT);
        var vergangen = await Termin(new DateTime(2026, 10, 31), TerminStatus.BESTAETIGT);

        var liste = await service.Liste(Heute);

        Assert.That(liste.Select(d => d.Id), Is.EqualTo(new[] { vergangen.Id }));
    }

    /// <summary>Die neuesten Termine stehen oben.</summary>
    [Test]
    public async Task Neueste_zuerst()
    {
        var alt = await Termin(new DateTime(2025, 1, 1), TerminStatus.BESTAETIGT);
        var neu = await Termin(new DateTime(2026, 1, 1), TerminStatus.BESTAETIGT);

        Assert.That((await service.Liste(Heute)).Select(d => d.Id), Is.EqualTo(new[] { neu.Id, alt.Id }));
    }

    /// <summary>Auch sehr alte Termine fallen auf – die Altfälle schließt man gesammelt ab.</summary>
    [Test]
    public async Task Auch_Termine_vor_2000_fallen_auf()
    {
        var alt = await Termin(new DateTime(1995, 6, 1), TerminStatus.BESTAETIGT);

        Assert.That((await service.Liste(Heute)).Select(d => d.Id), Is.EqualTo(new[] { alt.Id }));
    }
}
