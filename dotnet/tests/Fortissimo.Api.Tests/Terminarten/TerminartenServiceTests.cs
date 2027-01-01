using Fortissimo.Api.Common;
using Fortissimo.Api.Terminarten;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Terminarten;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Terminarten;

public class TerminartenServiceTests
{
    private FortissimoDbContext db = null!;
    private TerminartenService service = null!;
    private int piccoloId;

    private Testdatenbank datenbank = null!;

    // mitSeed: false - diese Klasse rief bisher kein Seed.Ausfuehren, und der Seed legt
    // sieben Terminarten an, darunter die "Hochzeit", die die Tests hier selbst anlegen.
    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("terminarten", mitSeed: false);

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        var piccolo = new Instrumententyp { Wert = "Piccolo" };
        db.Instrumententypen.Add(piccolo);
        await db.SaveChangesAsync();
        piccoloId = piccolo.Id;
        service = new TerminartenService(new TerminartenRepository(db), db);
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    // terminarten.service.spec.ts: "lists all Terminarten"
    [Test]
    public async Task Listet_alle_Terminarten()
    {
        await service.Create(new CreateTerminartDto { Wert = "Hochzeit", Mindestbesetzung = [] });
        var alle = await service.FindAll();
        Assert.That(alle.Select(t => t.Wert), Does.Contain("Hochzeit"));
    }

    // terminarten.service.spec.ts: "creates a Terminart with Mindestbesetzung"
    [Test]
    public async Task Legt_eine_Terminart_mit_Mindestbesetzung_an()
    {
        var t = await service.Create(new CreateTerminartDto
        {
            Wert = "Hochzeit", PreisvorschlagCent = 60000,
            Mindestbesetzung = [new MindestbesetzungSchreibDto { InstrumententypId = piccoloId, Stimme = 1, Anzahl = 2 }],
        });
        Assert.That(t.Wert, Is.EqualTo("Hochzeit"));
        Assert.That(t.PreisvorschlagCent, Is.EqualTo(60000));
        Assert.That(t.Mindestbesetzung, Has.Count.EqualTo(1));
        Assert.That(t.Mindestbesetzung[0].InstrumententypId, Is.EqualTo(piccoloId));
        Assert.That(t.Mindestbesetzung[0].Anzahl, Is.EqualTo(2));
        Assert.That(t.Mindestbesetzung[0].TerminartId, Is.EqualTo(t.Id));
    }

    [Test]
    public void Anlegen_mit_erfundener_Instrumententyp_Id_ist_400() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Create(new CreateTerminartDto
        {
            Wert = "Hochzeit", Mindestbesetzung = [new MindestbesetzungSchreibDto { InstrumententypId = 999999, Stimme = 1, Anzahl = 1 }],
        }))!.StatusCode, Is.EqualTo(400));

    // terminarten.service.spec.ts: "throws NotFoundException when updating a non-existent Terminart"
    [Test]
    public void Aendern_einer_unbekannten_Terminart_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Update(9999, new UpdateTerminartDto()))!.StatusCode, Is.EqualTo(404));

    // terminarten.service.spec.ts: "updates an existing Terminart and replaces the Mindestbesetzung"
    [Test]
    public async Task Aendern_ersetzt_die_Mindestbesetzung_vollstaendig()
    {
        var angelegt = await service.Create(new CreateTerminartDto
        {
            Wert = "Hochzeit", Mindestbesetzung = [new MindestbesetzungSchreibDto { InstrumententypId = piccoloId, Stimme = 1, Anzahl = 2 }],
        });
        var geaendert = await service.Update(angelegt.Id, new UpdateTerminartDto
        { Mindestbesetzung = Feld<List<MindestbesetzungSchreibDto>>.Mit([new MindestbesetzungSchreibDto { InstrumententypId = piccoloId, Stimme = 1, Anzahl = 1 }]) });
        Assert.That(geaendert.Mindestbesetzung, Has.Count.EqualTo(1));
        Assert.That(geaendert.Mindestbesetzung[0].Anzahl, Is.EqualTo(1));
    }

    // PreisvorschlagCent ist in der TS-Vorlage `number | null` - anders als
    // Probenreihe.Wochentag muss ein explizites null hier tatsaechlich loeschen.
    [Test]
    public async Task PreisvorschlagCent_laesst_sich_auf_null_loeschen()
    {
        var angelegt = await service.Create(new CreateTerminartDto { Wert = "Hochzeit", PreisvorschlagCent = 60000, Mindestbesetzung = [] });
        var geaendert = await service.Update(angelegt.Id, new UpdateTerminartDto { PreisvorschlagCent = Feld<int?>.Mit(null) });
        Assert.That(geaendert.PreisvorschlagCent, Is.Null);
    }

    // Trap-Regression: die GET-Form traegt id/terminartId, die PATCH-Form
    // (MindestbesetzungSchreibDto) kennt beide Felder nicht.
    [Test]
    public void Verschachtelte_GET_Form_ist_kein_gueltiges_PATCH_Feld()
    {
        Assert.That(typeof(MindestbesetzungSchreibDto).GetProperty("Id"), Is.Null);
        Assert.That(typeof(MindestbesetzungSchreibDto).GetProperty("TerminartId"), Is.Null);
    }
}
