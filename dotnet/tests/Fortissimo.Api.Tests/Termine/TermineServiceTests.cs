using Fortissimo.Api.Common;
using Fortissimo.Api.Termine;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Terminarten;
using Fortissimo.Shared.Termine;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Termine;

public class TermineServiceTests
{
    private FortissimoDbContext db = null!;
    private TermineService service = null!;
    private int piccoloId;
    private int terminartId;
    private int mitgliedsstatusId;

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("termine");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        mitgliedsstatusId = (await db.StammdatenWerte.Where(w => w.Kategorie.Key == "mitgliedsstatus").FirstAsync()).Id;

        var piccolo = new Instrumententyp { Wert = "Piccolo" };
        db.Instrumententypen.Add(piccolo);
        var terminart = new Terminart { Wert = "Hochzeit", PreisvorschlagCent = 60000 };
        terminart.TerminartMindestbesetzung.Add(new TerminartMindestbesetzung { Instrumententyp = piccolo, Stimme = 1, Anzahl = 3 });
        db.Terminarten.Add(terminart);
        await db.SaveChangesAsync();
        piccoloId = piccolo.Id;
        terminartId = terminart.Id;

        service = new TermineService(new TermineRepository(db), new TerminAbschlussService(db));
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    private CreateTerminDto NeuesTerminDto(int? terminartOverride = null) => new()
    { Bezeichnung = "Hochzeit Müller", Datum = new DateTime(2026, 6, 1), TerminartId = terminartOverride ?? terminartId };

    private async Task<int> NeuesMitglied()
    {
        var m = new Mitglied { Vorname = "Max", Nachname = $"Muster-{Guid.NewGuid():N}", MitgliedsstatusId = mitgliedsstatusId };
        db.Mitglieder.Add(m);
        await db.SaveChangesAsync();
        return m.Id;
    }

    // termine.service.spec.ts: "lists all Termine"
    [Test]
    public async Task Listet_alle_Termine()
    {
        await service.Create(NeuesTerminDto());
        var alle = await service.FindAll();
        Assert.That(alle.Select(t => t.Bezeichnung), Does.Contain("Hochzeit Müller"));
    }

    // termine.service.spec.ts: "throws NotFoundException when creating with a non-existent Terminart"
    [Test]
    public void Anlegen_mit_unbekannter_Terminart_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Create(NeuesTerminDto(999999)))!.StatusCode, Is.EqualTo(404));

    // termine.service.spec.ts: "creates a Termin, taking price and Mindestbesetzung from the Terminart when omitted"
    [Test]
    public async Task Anlegen_ohne_Preis_und_Mindestbesetzung_uebernimmt_die_Terminart()
    {
        var t = await service.Create(NeuesTerminDto());
        Assert.That(t.PreisCent, Is.EqualTo(60000));
        Assert.That(t.Mindestbesetzung, Has.Count.EqualTo(1));
        Assert.That(t.Mindestbesetzung[0].InstrumententypId, Is.EqualTo(piccoloId));
        Assert.That(t.Mindestbesetzung[0].Anzahl, Is.EqualTo(3));
        Assert.That(t.Mindestbesetzung[0].TerminId, Is.EqualTo(t.Id));
    }

    // termine.service.spec.ts: "creates a Termin, keeping an explicitly given price and Mindestbesetzung"
    [Test]
    public async Task Anlegen_mit_explizitem_Preis_0_und_leerer_Mindestbesetzung_uebernimmt_beides()
    {
        var dto = NeuesTerminDto();
        dto.PreisCent = 0;
        dto.Mindestbesetzung = [];
        var t = await service.Create(dto);
        Assert.That(t.PreisCent, Is.EqualTo(0));
        Assert.That(t.Mindestbesetzung, Is.Empty);
    }

    // termine.service.spec.ts: "throws NotFoundException when updating a non-existent Termin"
    [Test]
    public void Aendern_eines_unbekannten_Termins_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Update(9999, new UpdateTerminDto()))!.StatusCode, Is.EqualTo(404));

    // termine.service.spec.ts: "throws NotFoundException when getting attendance for a non-existent Termin"
    [Test]
    public void Anwesenheit_eines_unbekannten_Termins_lesen_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.GetAnwesenheit(9999))!.StatusCode, Is.EqualTo(404));

    // termine.service.spec.ts: "sets attendance for an existing Termin"
    [Test]
    public async Task Setzt_Anwesenheit_fuer_einen_bestehenden_Termin()
    {
        var t = await service.Create(NeuesTerminDto());
        var mitgliedId = await NeuesMitglied();

        await service.SetAnwesenheit(t.Id, [mitgliedId]);
        Assert.That(await service.GetAnwesenheit(t.Id), Is.EquivalentTo(new[] { mitgliedId }));
    }

    // Transaktion (Plan 2/Stapel 4): ein zweiter Aufruf ersetzt die Anwesenheitsliste
    // vollstaendig, statt zu ergaenzen - "delete all, then insert" muss beide Schritte
    // wirklich ausfuehren (nicht nur den ersten).
    [Test]
    public async Task SetAnwesenheit_ersetzt_die_Liste_vollstaendig_statt_zu_ergaenzen()
    {
        var t = await service.Create(NeuesTerminDto());
        var m1 = await NeuesMitglied();
        var m2 = await NeuesMitglied();

        await service.SetAnwesenheit(t.Id, [m1, m2]);
        await service.SetAnwesenheit(t.Id, [m2]);

        Assert.That(await service.GetAnwesenheit(t.Id), Is.EquivalentTo(new[] { m2 }));
    }

    [Test]
    public async Task SetEinzelAnwesenheit_setzt_und_loescht_ohne_die_uebrigen_anzufassen()
    {
        var t = await service.Create(NeuesTerminDto());
        var m1 = await NeuesMitglied();
        var m2 = await NeuesMitglied();
        await service.SetAnwesenheit(t.Id, [m1]);

        await service.SetEinzelAnwesenheit(t.Id, m2, true);
        Assert.That(await service.GetAnwesenheit(t.Id), Is.EquivalentTo(new[] { m1, m2 }));

        await service.SetEinzelAnwesenheit(t.Id, m1, false);
        Assert.That(await service.GetAnwesenheit(t.Id), Is.EquivalentTo(new[] { m2 }));
    }

    // Ein zweiter "true"-Aufruf fuer dasselbe Mitglied darf nicht am Eindeutigkeitsindex
    // scheitern (Prisma-Upsert-Aequivalent, siehe TermineRepository.SetEinzelAnwesenheit).
    [Test]
    public async Task SetEinzelAnwesenheit_ist_ein_gefahrloses_zweites_Mal_aufrufbar()
    {
        var t = await service.Create(NeuesTerminDto());
        var m = await NeuesMitglied();

        await service.SetEinzelAnwesenheit(t.Id, m, true);
        Assert.DoesNotThrowAsync(() => service.SetEinzelAnwesenheit(t.Id, m, true));
        Assert.That(await service.GetAnwesenheit(t.Id), Is.EquivalentTo(new[] { m }));
    }

    // termine.service.spec.ts, describe("getJahre"): "nimmt immer das aktuelle Jahr auf, auch ohne Termin darin"
    [Test]
    public async Task GetJahre_nimmt_immer_das_aktuelle_Jahr_auf()
    {
        var jahre = await service.GetJahre();
        Assert.That(jahre, Does.Contain(DateTime.UtcNow.Year));
        Assert.That(jahre, Is.Ordered.Descending);
    }

    // termine.service.spec.ts: "doppelt das aktuelle Jahr nicht, wenn der Bestand es schon enthaelt"
    [Test]
    public async Task GetJahre_doppelt_das_aktuelle_Jahr_nicht()
    {
        var dto = NeuesTerminDto();
        dto.Datum = new DateTime(DateTime.UtcNow.Year, 6, 1);
        await service.Create(dto);

        var jahre = await service.GetJahre();
        Assert.That(jahre.Count(j => j == DateTime.UtcNow.Year), Is.EqualTo(1));
    }

    [Test]
    public async Task FindByJahr_liefert_nur_Termine_dieses_Jahres_mit_Zusage_Zaehlung()
    {
        var t2026 = await service.Create(NeuesTerminDto());
        var dto2027 = NeuesTerminDto(); dto2027.Datum = new DateTime(2027, 1, 1);
        var t2027 = await service.Create(dto2027);

        var ergebnis2026 = await service.FindByJahr(2026);
        Assert.That(ergebnis2026.Select(t => t.Id), Does.Contain(t2026.Id));
        Assert.That(ergebnis2026.Select(t => t.Id), Does.Not.Contain(t2027.Id));
        var eigener = ergebnis2026.Single(t => t.Id == t2026.Id);
        Assert.That(eigener.ZusageZahlen, Is.EqualTo(new ZusageZahlenDto(0, 0, 0)));
    }

    // Kalenderjahresgrenze: der 1. Januar 00:00 UTC gehoert zum neuen, der 31. Dezember
    // 23:59 UTC zum alten Jahr - beides UTC-Mitternacht-Vergleiche (siehe
    // TermineRepository.FindByJahr).
    [Test]
    public async Task FindByJahr_zieht_die_Grenze_exakt_an_Silvester_UTC()
    {
        var silvester = NeuesTerminDto(); silvester.Datum = new DateTime(2026, 12, 31);
        var neujahr = NeuesTerminDto(); neujahr.Datum = new DateTime(2027, 1, 1);
        var tSilvester = await service.Create(silvester);
        var tNeujahr = await service.Create(neujahr);

        var jahr2026 = await service.FindByJahr(2026);
        var jahr2027 = await service.FindByJahr(2027);
        Assert.That(jahr2026.Select(t => t.Id), Does.Contain(tSilvester.Id));
        Assert.That(jahr2026.Select(t => t.Id), Does.Not.Contain(tNeujahr.Id));
        Assert.That(jahr2027.Select(t => t.Id), Does.Contain(tNeujahr.Id));
        Assert.That(jahr2027.Select(t => t.Id), Does.Not.Contain(tSilvester.Id));
    }

    [Test]
    public async Task FindAll_liefert_Spielauftrag_Status_wenn_vorhanden()
    {
        var t = await service.Create(NeuesTerminDto());
        db.Spielauftraege.Add(new Spielauftrag { TerminId = t.Id, Status = SpielauftragStatus.ERSTELLT });
        await db.SaveChangesAsync();

        var alle = await service.FindAll();
        var eigener = alle.Single(x => x.Id == t.Id);
        Assert.That(eigener.Spielauftrag, Is.EqualTo(new TerminSpielauftragDto(SpielauftragStatus.ERSTELLT)));
        Assert.That(eigener.Rechnung, Is.Null);
    }

    // Nullbare Felder (anders als Bezeichnung/Datum/TerminartId/Status) muessen sich mit
    // Feld&lt;T&gt;.Mit(null) wieder loeschen lassen (Stapel-1-Fund).
    [Test]
    public async Task Nullbare_Felder_lassen_sich_wieder_loeschen()
    {
        var dto = NeuesTerminDto();
        dto.Auftrittsort = "Marktplatz"; dto.AuftrittsortUhrzeit = "11:00"; dto.Treffpunkt = "Vereinsheim";
        dto.TreffpunktUhrzeit = "09:30"; dto.DauerGesamtMinuten = 90; dto.DauerAuftrittMinuten = 30;
        dto.Ablaufplan = "Anreise, Auftritt, Rueckfahrt"; dto.KundeId = null; dto.PreisCent = 500;
        dto.ZusageAblaufdatum = new DateTime(2026, 5, 1);
        var angelegt = await service.Create(dto);

        var geaendert = await service.Update(angelegt.Id, new UpdateTerminDto
        {
            Auftrittsort = Feld<string>.Mit(null), AuftrittsortUhrzeit = Feld<string>.Mit(null),
            Treffpunkt = Feld<string>.Mit(null), TreffpunktUhrzeit = Feld<string>.Mit(null),
            DauerGesamtMinuten = Feld<int?>.Mit(null), DauerAuftrittMinuten = Feld<int?>.Mit(null),
            Ablaufplan = Feld<string>.Mit(null), KundeId = Feld<int?>.Mit(null), PreisCent = Feld<int?>.Mit(null),
            ZusageAblaufdatum = Feld<DateTime?>.Mit(null),
        });

        Assert.That(geaendert.Auftrittsort, Is.Null);
        Assert.That(geaendert.AuftrittsortUhrzeit, Is.Null);
        Assert.That(geaendert.Treffpunkt, Is.Null);
        Assert.That(geaendert.TreffpunktUhrzeit, Is.Null);
        Assert.That(geaendert.DauerGesamtMinuten, Is.Null);
        Assert.That(geaendert.DauerAuftrittMinuten, Is.Null);
        Assert.That(geaendert.Ablaufplan, Is.Null);
        Assert.That(geaendert.KundeId, Is.Null);
        Assert.That(geaendert.PreisCent, Is.Null);
        Assert.That(geaendert.ZusageAblaufdatum, Is.Null);
    }

    [Test]
    public async Task Aendern_ersetzt_die_Mindestbesetzung_vollstaendig()
    {
        var angelegt = await service.Create(NeuesTerminDto());
        var geaendert = await service.Update(angelegt.Id, new UpdateTerminDto
        {
            Mindestbesetzung = Feld<List<MindestbesetzungSchreibDto>>.Mit(
                [new MindestbesetzungSchreibDto { InstrumententypId = piccoloId, Stimme = 2, Anzahl = 9 }]),
        });
        Assert.That(geaendert.Mindestbesetzung, Has.Count.EqualTo(1));
        Assert.That(geaendert.Mindestbesetzung[0].Anzahl, Is.EqualTo(9));
    }

    // Trap-Regression (nested-response-roundtrip-validation-bug): die GET-Form traegt
    // Id/TerminId, die PATCH-Form (MindestbesetzungSchreibDto, aus Terminarten
    // wiederverwendet) kennt beide Felder nicht.
    [Test]
    public void Verschachtelte_GET_Form_ist_kein_gueltiges_PATCH_Feld()
    {
        Assert.That(typeof(MindestbesetzungSchreibDto).GetProperty("Id"), Is.Null);
        Assert.That(typeof(MindestbesetzungSchreibDto).GetProperty("TerminId"), Is.Null);
    }

    /// <summary>Copying keeps the stored name of a deleted customer; assigning a new customer drops it.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [Test]
    public async Task Gespeicherter_Kundenname_wird_kopiert_und_durch_neuen_Kunden_ersetzt()
    {
        var alt = await service.Create(NeuesTerminDto());
        await db.Termine.Where(t => t.Id == alt.Id).ExecuteUpdateAsync(s => s.SetProperty(t => t.KundeName, "Früher"));
        db.ChangeTracker.Clear();

        var kopie = await service.Kopiere(alt.Id);
        var ohneKunde = await service.Update(alt.Id, new UpdateTerminDto { KundeId = Feld<int?>.Mit(null) });
        var kunde = new Kunde { Name = "Neu" };
        db.Kunden.Add(kunde);
        await db.SaveChangesAsync();
        var mitKunde = await service.Update(alt.Id, new UpdateTerminDto { KundeId = Feld<int?>.Mit(kunde.Id) });

        Assert.Multiple(() =>
        {
            Assert.That(kopie.KundeName, Is.EqualTo("Früher"));
            Assert.That(ohneKunde.KundeName, Is.EqualTo("Früher"));
            Assert.That(mitKunde.KundeName, Is.Null);
        });
    }
}
