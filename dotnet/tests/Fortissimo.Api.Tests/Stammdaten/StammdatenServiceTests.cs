using Fortissimo.Api.Common;
using Fortissimo.Api.Stammdaten;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Stammdaten;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Stammdaten;

public class StammdatenServiceTests
{
    private FortissimoDbContext db = null!;
    private StammdatenService service = null!;

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("stammdaten");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        service = new StammdatenService(new StammdatenRepository(db));
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    // stammdaten.service.spec.ts: "listWerte throws NotFoundException for an unknown category"
    [Test]
    public void Unbekannte_Kategorie_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.ListWerte("unbekannt", false))!.StatusCode, Is.EqualTo(404));

    // stammdaten.service.spec.ts: "listWerte returns the active values of a known category"
    [Test]
    public async Task Liefert_nur_aktive_Werte_einer_bekannten_Kategorie_ohne_alle_Parameter()
    {
        var kategorie = await db.StammdatenKategorien.Include(k => k.Werte).SingleAsync(k => k.Key == "anreden");
        var inaktiv = kategorie.Werte.First();
        inaktiv.Aktiv = false;
        await db.SaveChangesAsync();

        var werte = await service.ListWerte("anreden", false);

        Assert.That(werte, Has.All.Matches<StammdatenWertDto>(w => w.Aktiv));
        Assert.That(werte.Select(w => w.Id), Does.Not.Contain(inaktiv.Id));
    }

    [Test]
    public async Task Mit_alle_liefert_auch_inaktive_Werte()
    {
        var kategorie = await db.StammdatenKategorien.Include(k => k.Werte).SingleAsync(k => k.Key == "anreden");
        var inaktiv = kategorie.Werte.First();
        inaktiv.Aktiv = false;
        await db.SaveChangesAsync();

        var werte = await service.ListWerte("anreden", true);

        Assert.That(werte.Select(w => w.Id), Does.Contain(inaktiv.Id));
    }

    [Test]
    public async Task Listet_alle_Kategorien_alphabetisch_nach_Label()
    {
        var kategorien = await service.ListKategorien();
        var namen = kategorien.Select(k => k.Label).ToList();
        // Deutsch sortiert, nicht nach Zeichenwert: "Ämter" gehoert zu A, nicht hinter Z.
        // Genau daran ist die Datenbank-Sortierung gescheitert, als die Kategorie am
        // 2026-09-15 hinzukam - deshalb sortiert das Repository seither selbst.
        var deutsch = StringComparer.Create(new System.Globalization.CultureInfo("de-DE"), ignoreCase: false);
        Assert.That(namen, Is.Ordered.Using<string>(deutsch));
        Assert.That(namen, Does.Contain("Anreden"));
        Assert.That(namen[0], Is.EqualTo("Ämter"));
    }

    [Test]
    public void Anlegen_in_unbekannter_Kategorie_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.CreateWert("unbekannt", new CreateWertDto { Wert = "X" }))!.StatusCode, Is.EqualTo(404));

    [Test]
    public async Task Anlegen_setzt_Defaults_fuer_Sortierung_und_Aktiv()
    {
        var wert = await service.CreateWert("anreden", new CreateWertDto { Wert = "Prof." });
        Assert.That(wert.Sortierung, Is.EqualTo(0));
        Assert.That(wert.Aktiv, Is.True);
    }

    [Test]
    public void Aendern_eines_unbekannten_Werts_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.UpdateWert(9999, new UpdateWertDto()))!.StatusCode, Is.EqualTo(404));

    [Test]
    public async Task Aendern_setzt_nur_das_gesetzte_Feld()
    {
        var angelegt = await service.CreateWert("anreden", new CreateWertDto { Wert = "Prof. Dr." });
        var geaendert = await service.UpdateWert(angelegt.Id, new UpdateWertDto { Aktiv = Feld<bool?>.Mit(false) });
        Assert.That(geaendert.Aktiv, Is.False);
        Assert.That(geaendert.Wert, Is.EqualTo("Prof. Dr."));
    }
}
