using Fortissimo.Api.Common;
using Fortissimo.Api.Einzelproben;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Einzelproben;
using Fortissimo.Shared.Json;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Einzelproben;

public class EinzelprobenServiceTests
{
    private FortissimoDbContext db = null!;
    private EinzelprobenService service = null!;
    private int probenreiheId;
    private int mitgliedsstatusId;

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("einzelproben");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        probenreiheId = (await db.Probenreihen.FirstAsync()).Id;
        mitgliedsstatusId = (await db.StammdatenWerte.Where(w => w.Kategorie.Key == "mitgliedsstatus").FirstAsync()).Id;
        service = new EinzelprobenService(new EinzelprobenRepository(db));
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    private async Task<int> NeuesMitglied()
    {
        var m = new Mitglied { Vorname = "Max", Nachname = $"Muster-{Guid.NewGuid():N}", MitgliedsstatusId = mitgliedsstatusId };
        db.Mitglieder.Add(m);
        await db.SaveChangesAsync();
        return m.Id;
    }

    // einzelproben.service.spec.ts: "lists all Einzelproben of a Probenreihe"
    [Test]
    public async Task Listet_alle_Einzelproben_einer_Probenreihe()
    {
        await service.Create(probenreiheId, new CreateEinzelprobeDto { Datum = new DateTime(2026, 9, 1) });
        var alle = await service.FindAllForProbenreihe(probenreiheId);
        Assert.That(alle, Has.Count.EqualTo(1));
        Assert.That(alle[0].ProbenreiheId, Is.EqualTo(probenreiheId));
    }

    // einzelproben.service.spec.ts: "creates an Einzelprobe for a Probenreihe"
    [Test]
    public async Task Legt_eine_Einzelprobe_mit_Default_Status_an()
    {
        var e = await service.Create(probenreiheId, new CreateEinzelprobeDto { Datum = new DateTime(2026, 9, 1) });
        Assert.That(e.Status, Is.EqualTo(EinzelprobeStatus.STATTFINDEND));
        Assert.That(e.Datum.Date, Is.EqualTo(new DateTime(2026, 9, 1)));
    }

    // einzelproben.service.spec.ts: "throws NotFoundException when updating a non-existent Einzelprobe"
    [Test]
    public void Aendern_einer_unbekannten_Einzelprobe_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Update(9999, new UpdateEinzelprobeDto()))!.StatusCode, Is.EqualTo(404));

    // einzelproben.service.spec.ts: "throws NotFoundException when deleting a non-existent Einzelprobe"
    [Test]
    public void Loeschen_einer_unbekannten_Einzelprobe_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Delete(9999))!.StatusCode, Is.EqualTo(404));

    // einzelproben.service.spec.ts: "deletes an existing Einzelprobe"
    [Test]
    public async Task Loescht_eine_bestehende_Einzelprobe()
    {
        var e = await service.Create(probenreiheId, new CreateEinzelprobeDto { Datum = new DateTime(2026, 9, 1) });
        await service.Delete(e.Id);
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.FindById(e.Id))!.StatusCode, Is.EqualTo(404));
    }

    // Loeschen muss auch die Anwesenheitszeilen mitnehmen. Bis v3.1.29 tat das die Methode
    // selbst (Transaktion aus Plan 2/Stapel 4), weil der Fremdschluessel auf Restrict stand;
    // seither nimmt die Datenbank sie mit (Befund D-1). Der Test bleibt woertlich derselbe -
    // er beschreibt das Verhalten, nicht seinen Ort.
    [Test]
    public async Task Loeschen_nimmt_die_Anwesenheitszeilen_mit()
    {
        var e = await service.Create(probenreiheId, new CreateEinzelprobeDto { Datum = new DateTime(2026, 9, 1) });
        var mitgliedId = await NeuesMitglied();
        await service.SetAnwesenheit(e.Id, [mitgliedId]);

        Assert.DoesNotThrowAsync(() => service.Delete(e.Id));
        Assert.That(await db.ProbenAnwesenheiten.Where(p => p.EinzelprobeId == e.Id).CountAsync(), Is.EqualTo(0));
    }

    /// Und dasselbe **am Dienst vorbei**: Erst das beweist, dass die Regel im Schema steht
    /// und nicht nur im Repository. Rohes SQL, nicht EF - EF wuerde die Regel selbst
    /// anwenden und damit verdecken, was die Datenbank tut.
    [Test]
    public async Task Auch_ein_Loeschen_am_Dienst_vorbei_nimmt_die_Anwesenheitszeilen_mit()
    {
        var e = await service.Create(probenreiheId, new CreateEinzelprobeDto { Datum = new DateTime(2026, 9, 1) });
        var mitgliedId = await NeuesMitglied();
        await service.SetAnwesenheit(e.Id, [mitgliedId]);

        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM \"Einzelprobe\" WHERE id = {e.Id}");

        Assert.That(await db.ProbenAnwesenheiten.Where(p => p.EinzelprobeId == e.Id).CountAsync(), Is.EqualTo(0));
    }

    // einzelproben.service.spec.ts: "returns the anwesende Mitglied-IDs for an Einzelprobe"
    [Test]
    public async Task Liefert_die_anwesenden_Mitglied_Ids()
    {
        var e = await service.Create(probenreiheId, new CreateEinzelprobeDto { Datum = new DateTime(2026, 9, 1) });
        var m1 = await NeuesMitglied();
        var m2 = await NeuesMitglied();
        await service.SetAnwesenheit(e.Id, [m1, m2]);
        Assert.That(await service.GetAnwesenheit(e.Id), Is.EquivalentTo(new[] { m1, m2 }));
    }

    // einzelproben.service.spec.ts: "throws NotFoundException when getting Anwesenheit for a non-existent Einzelprobe"
    [Test]
    public void Anwesenheit_einer_unbekannten_Einzelprobe_lesen_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.GetAnwesenheit(9999))!.StatusCode, Is.EqualTo(404));

    // einzelproben.service.spec.ts: "replaces the Anwesenheitsliste for an Einzelprobe"
    [Test]
    public async Task SetAnwesenheit_ersetzt_die_Liste_vollstaendig()
    {
        var e = await service.Create(probenreiheId, new CreateEinzelprobeDto { Datum = new DateTime(2026, 9, 1) });
        var m1 = await NeuesMitglied();
        var m2 = await NeuesMitglied();
        await service.SetAnwesenheit(e.Id, [m1, m2]);
        await service.SetAnwesenheit(e.Id, [m2]);
        Assert.That(await service.GetAnwesenheit(e.Id), Is.EquivalentTo(new[] { m2 }));
    }

    // einzelproben.service.spec.ts: "throws NotFoundException when setting Anwesenheit for a non-existent Einzelprobe"
    [Test]
    public void SetAnwesenheit_fuer_unbekannte_Einzelprobe_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.SetAnwesenheit(9999, [1, 2]))!.StatusCode, Is.EqualTo(404));

    // einzelproben.service.spec.ts: "returns an existing Einzelprobe by id"
    [Test]
    public async Task Findet_eine_bestehende_Einzelprobe_per_Id()
    {
        var e = await service.Create(probenreiheId, new CreateEinzelprobeDto { Datum = new DateTime(2026, 9, 1) });
        var gefunden = await service.FindById(e.Id);
        Assert.That(gefunden.Id, Is.EqualTo(e.Id));
        Assert.That(gefunden.ProbenreiheId, Is.EqualTo(probenreiheId));
    }

    // einzelproben.service.spec.ts: "throws NotFoundException when finding a non-existent Einzelprobe by id"
    [Test]
    public void Finden_einer_unbekannten_Einzelprobe_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.FindById(9999))!.StatusCode, Is.EqualTo(404));

    // Nullbare Felder muessen sich mit Feld&lt;T&gt;.Mit(null) wieder loeschen lassen.
    [Test]
    public async Task Nullbare_Felder_lassen_sich_wieder_loeschen()
    {
        var angelegt = await service.Create(probenreiheId, new CreateEinzelprobeDto
        {
            Datum = new DateTime(2026, 9, 1), AbweichenderProbenort = "Halle", SonderausruestungsHinweis = "Regenumhang",
            Probenplan = "Marschieren",
        });
        var geaendert = await service.Update(angelegt.Id, new UpdateEinzelprobeDto
        {
            AbweichenderProbenort = Feld<string>.Mit(null), SonderausruestungsHinweis = Feld<string>.Mit(null),
            Probenplan = Feld<string>.Mit(null),
        });
        Assert.That(geaendert.AbweichenderProbenort, Is.Null);
        Assert.That(geaendert.SonderausruestungsHinweis, Is.Null);
        Assert.That(geaendert.Probenplan, Is.Null);
    }

    [Test]
    public async Task Status_laesst_sich_auf_ausgefallen_aendern()
    {
        var angelegt = await service.Create(probenreiheId, new CreateEinzelprobeDto { Datum = new DateTime(2026, 9, 1) });
        var geaendert = await service.Update(angelegt.Id, new UpdateEinzelprobeDto { Status = Feld<EinzelprobeStatus?>.Mit(EinzelprobeStatus.AUSGEFALLEN) });
        Assert.That(geaendert.Status, Is.EqualTo(EinzelprobeStatus.AUSGEFALLEN));
    }
}
