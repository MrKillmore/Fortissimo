using Fortissimo.Api.Common;
using Fortissimo.Api.Mitglieder;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Mitglieder;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Mitglieder;

public class MitgliederServiceTests
{
    private FortissimoDbContext db = null!;
    private MitgliederService service = null!;
    private int aktivId, passivId, anredeId, geschlechtId, probenreiheId, jackengroesseId, hosengroesseId;
    private int zweiteProbenreiheId, ausbilderAmtId, kassenwartAmtId;

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("mitglieder");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        var stati = await db.StammdatenWerte.Where(w => w.Kategorie.Key == "mitgliedsstatus").ToListAsync();
        aktivId = stati.Single(w => w.Wert == "aktiv").Id;
        passivId = stati.Single(w => w.Wert == "passiv").Id;
        anredeId = (await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "anreden" && w.Wert == "Herr")).Id;
        geschlechtId = (await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "geschlecht" && w.Wert == "männlich")).Id;
        probenreiheId = (await db.Probenreihen.SingleAsync(p => p.Wert == "Hauptprobe")).Id;
        zweiteProbenreiheId = (await db.Probenreihen.SingleAsync(p => p.Wert == "Anfängerprobe")).Id;
        ausbilderAmtId = (await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "aemter" && w.Wert == "Ausbilder")).Id;
        kassenwartAmtId = (await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "aemter" && w.Wert == "Kassenwart")).Id;
        jackengroesseId = (await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "jackengroessen" && w.Wert == "Herren 50")).Id;
        hosengroesseId = (await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "hosengroessen" && w.Wert == "Herren 50")).Id;
        service = new MitgliederService(new MitgliederRepository(db));
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    // mitglieder.service.spec.ts: "findAll marks a member born more than 18 years ago as not minderjaehrig"
    [Test]
    public async Task Vor_mehr_als_18_Jahren_geboren_ist_nicht_minderjaehrig()
    {
        await service.Create(new CreateMitgliedDto { Vorname = "Anna", Nachname = "Muster", MitgliedsstatusId = aktivId, Geburtsdatum = new DateTime(1990, 1, 1) });
        var alle = await service.FindAll();
        Assert.That(alle.Single(m => m.Vorname == "Anna").Minderjaehrig, Is.False);
    }

    // mitglieder.service.spec.ts: "findAll marks a member born less than 18 years ago as minderjaehrig"
    [Test]
    public async Task Vor_weniger_als_18_Jahren_geboren_ist_minderjaehrig()
    {
        var geburtsdatum = DateTime.UtcNow.Date.AddYears(-10);
        await service.Create(new CreateMitgliedDto { Vorname = "Jan", Nachname = "Jung", MitgliedsstatusId = aktivId, Geburtsdatum = geburtsdatum });
        var alle = await service.FindAll();
        Assert.That(alle.Single(m => m.Vorname == "Jan").Minderjaehrig, Is.True);
    }

    // mitglieder.service.spec.ts: "findAll marks a member with no birthdate as not minderjaehrig"
    [Test]
    public async Task Ohne_Geburtsdatum_ist_nicht_minderjaehrig()
    {
        await service.Create(new CreateMitgliedDto { Vorname = "Ohne", Nachname = "Datum", MitgliedsstatusId = aktivId });
        var alle = await service.FindAll();
        Assert.That(alle.Single(m => m.Vorname == "Ohne").Minderjaehrig, Is.False);
    }

    // mitglieder.service.spec.ts: "findAll marks a member who turns 18 today as not minderjaehrig"
    [Test]
    public async Task Am_18_Geburtstag_ist_nicht_mehr_minderjaehrig()
    {
        var geburtsdatum = DateTime.UtcNow.Date.AddYears(-18);
        await service.Create(new CreateMitgliedDto { Vorname = "Achtzehn", Nachname = "Heute", MitgliedsstatusId = aktivId, Geburtsdatum = geburtsdatum });
        var alle = await service.FindAll();
        Assert.That(alle.Single(m => m.Vorname == "Achtzehn").Minderjaehrig, Is.False);
    }

    // mitglieder.service.spec.ts: "findById throws NotFoundException for an unknown id"
    [Test]
    public void Unbekanntes_Mitglied_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.FindById(9999))!.StatusCode, Is.EqualTo(404));

    // mitglieder.service.spec.ts: "update throws NotFoundException for an unknown id"
    [Test]
    public void Aendern_eines_unbekannten_Mitglieds_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Update(9999, new UpdateMitgliedDto()))!.StatusCode, Is.EqualTo(404));

    // mitglieder.service.spec.ts: "update with geburtsdatum: null clears the date instead of writing the epoch"
    [Test]
    public async Task Geburtsdatum_null_loescht_das_Datum()
    {
        var angelegt = await service.Create(new CreateMitgliedDto { Vorname = "Anna", Nachname = "Muster", MitgliedsstatusId = aktivId, Geburtsdatum = new DateTime(1990, 1, 1) });
        var geaendert = await service.Update(angelegt.Id, new UpdateMitgliedDto { Geburtsdatum = Feld<DateTime?>.Mit(null) });
        Assert.That(geaendert.Geburtsdatum, Is.Null);
    }

    // mitglieder.service.spec.ts: "update with vorname: null throws BadRequestException and never calls
    // repository.update" - `[FeldMindestlaenge]`/`[FeldPflicht]` (siehe UpdateMitgliedDto) werten nur ueber
    // die ASP.NET-Modellbindung aus, nicht bei einem direkten Serviceaufruf ohne HTTP-Pipeline (anders als
    // die TS-Vorlage, die den Check von Hand im Service-Code macht) - deshalb steht der Wire-Test dafuer in
    // MitgliederControllerTests (Patch_mit_vorname_null_liefert_400 und die Geschwistertests fuer
    // mitgliedsstatusId/istAusbilder/nimmtAnSpielterminenTeil), nicht hier. Vgl. KundenControllerTests
    // (Patch_mit_status_null_liefert_400), wo derselbe Weg schon in Stapel 1 gewaehlt wurde.

    // mitglieder.service.spec.ts: "update passes through only the fields actually present in the DTO"
    [Test]
    public async Task Aendern_aendert_nur_gesetzte_Felder()
    {
        var angelegt = await service.Create(new CreateMitgliedDto { Vorname = "Anna", Nachname = "Muster", MitgliedsstatusId = aktivId, Strasse = "Hauptstraße 1" });
        var geaendert = await service.Update(angelegt.Id, new UpdateMitgliedDto { Vorname = Feld<string>.Mit("Anne") });
        Assert.That(geaendert.Vorname, Is.EqualTo("Anne"));
        Assert.That(geaendert.Strasse, Is.EqualTo("Hauptstraße 1"));
    }

    // mitglieder.service.spec.ts: "create normalizes omitted optional fields to null and
    // defaults istAusbilder to false". Das Ausbilder-Kennzeichen gibt es seit dem
    // 2026-09-15 nicht mehr - an seine Stelle tritt die (ohne Angabe leere) Aemterliste.
    [Test]
    public async Task Anlegen_setzt_Defaults()
    {
        var m = await service.Create(new CreateMitgliedDto { Vorname = "Anna", Nachname = "Muster", MitgliedsstatusId = aktivId });
        Assert.That(m.AnredeId, Is.Null);
        Assert.That(m.Aemter, Is.Empty);
        Assert.That(m.Probenreihen, Is.Empty);
        Assert.That(m.NimmtAnSpielterminenTeil, Is.True);
    }

    // Fund aus Stapel 1 (siehe Plan): jede echte Nullable-Spalte muss sich nach dem Setzen
    // ueber ein explizites `Feld.Mit(null)` auch wieder loeschen lassen. Alle 15 nullbaren
    // Spalten von Mitglied (siehe Aufgabenstellung Plan 2/Stapel 2): mitgliedsnummer,
    // anredeId, geschlechtId, geburtsdatum (eigener Test, s.o.), strasse, plz, ort,
    // telefon, email, eintrittsdatum, austrittsdatum, registerId, probenreihen (seit dem
    // 2026-09-15 eine Liste statt einer Spalte),
    // jackengroesseId, hosengroesseId - Review-Fund: diese Methode deckte zunaechst nur 9
    // der 14 hier zu pruefenden Spalten ab (anredeId/geschlechtId/probenreiheId/
    // jackengroesseId/hosengroesseId fehlten), obwohl das Repository denselben Pfad fuer
    // alle 15 nimmt - genau die Klasse Luecke, die die Stapel-1-Regression verursacht hat.
    [Test]
    public async Task Alle_nullbaren_Felder_lassen_sich_wieder_loeschen()
    {
        var angelegt = await service.Create(new CreateMitgliedDto
        {
            Vorname = "Anna", Nachname = "Muster", MitgliedsstatusId = aktivId,
            Mitgliedsnummer = "M-1", AnredeId = anredeId, GeschlechtId = geschlechtId, Strasse = "Hauptstraße 1",
            Plz = "28195", Ort = "Bremen", Telefon = "0421", Email = "anna@example.org",
            Eintrittsdatum = new DateTime(2020, 1, 1), Austrittsdatum = new DateTime(2021, 1, 1),
            RegisterId = passivId, ProbenreihenIds = [probenreiheId], JackengroesseId = jackengroesseId,
            HosengroesseId = hosengroesseId,
        });

        var geaendert = await service.Update(angelegt.Id, new UpdateMitgliedDto
        {
            Mitgliedsnummer = Feld<string>.Mit(null), AnredeId = Feld<int?>.Mit(null), GeschlechtId = Feld<int?>.Mit(null),
            Strasse = Feld<string>.Mit(null), Plz = Feld<string>.Mit(null),
            Ort = Feld<string>.Mit(null), Telefon = Feld<string>.Mit(null), Email = Feld<string>.Mit(null),
            Eintrittsdatum = Feld<DateTime?>.Mit(null), Austrittsdatum = Feld<DateTime?>.Mit(null),
            RegisterId = Feld<int?>.Mit(null), ProbenreihenIds = Feld<List<int>>.Mit([]),
            JackengroesseId = Feld<int?>.Mit(null), HosengroesseId = Feld<int?>.Mit(null),
        });

        Assert.Multiple(() =>
        {
            Assert.That(geaendert.Mitgliedsnummer, Is.Null);
            Assert.That(geaendert.AnredeId, Is.Null);
            Assert.That(geaendert.GeschlechtId, Is.Null);
            Assert.That(geaendert.Strasse, Is.Null);
            Assert.That(geaendert.Plz, Is.Null);
            Assert.That(geaendert.Ort, Is.Null);
            Assert.That(geaendert.Telefon, Is.Null);
            Assert.That(geaendert.Email, Is.Null);
            Assert.That(geaendert.Eintrittsdatum, Is.Null);
            Assert.That(geaendert.Austrittsdatum, Is.Null);
            Assert.That(geaendert.RegisterId, Is.Null);
            Assert.That(geaendert.Probenreihen, Is.Empty);
            Assert.That(geaendert.JackengroesseId, Is.Null);
            Assert.That(geaendert.HosengroesseId, Is.Null);
        });
    }

    // -- Aemter und Probenreihen (beide mehrfach, seit dem 2026-09-15) ---------------------

    /// Der Anlass der ganzen Umstellung: Ein Ausbilder ist auf der Anfaenger- UND auf der
    /// Hauptprobe, und er kann daneben noch Kassenwart sein.
    [Test]
    public async Task Ein_Mitglied_kann_mehrere_Aemter_und_mehrere_Probenreihen_haben()
    {
        var m = await service.Create(new CreateMitgliedDto
        {
            Vorname = "Vera", Nachname = "Vielseitig", MitgliedsstatusId = aktivId,
            AmtIds = [ausbilderAmtId, kassenwartAmtId],
            ProbenreihenIds = [probenreiheId, zweiteProbenreiheId],
        });

        Assert.Multiple(() =>
        {
            Assert.That(m.Aemter.Select(z => z.AmtId), Is.EquivalentTo(new[] { ausbilderAmtId, kassenwartAmtId }));
            Assert.That(m.Probenreihen.Select(z => z.ProbenreiheId), Is.EquivalentTo(new[] { probenreiheId, zweiteProbenreiheId }));
            // Die Zeilen tragen die eigene Id des Mitglieds, nicht die der Zuordnung -
            // sonst liesse sich die Antwort nicht auf das Mitglied zurueckfuehren.
            Assert.That(m.Aemter.Select(z => z.MitgliedId), Is.All.EqualTo(m.Id));
        });
    }

    /// Ein gesetztes `AmtIds` ersetzt die Liste VOLLSTAENDIG - eines bleibt, eines faellt
    /// weg, eines kommt hinzu. Genau hier ist der Fehler moeglich, den die Vortragsarten des
    /// Instrumententyps schon einmal hatten: dass unveraenderte Zuordnungen mit verschwinden.
    [Test]
    public async Task Update_ersetzt_die_Aemter_vollstaendig_und_laesst_unveraenderte_stehen()
    {
        var angelegt = await service.Create(new CreateMitgliedDto
        {
            Vorname = "Uwe", Nachname = "Umbau", MitgliedsstatusId = aktivId,
            AmtIds = [ausbilderAmtId],
        });
        var vorherigeZeile = await db.MitgliedAemter.SingleAsync(z => z.MitgliedId == angelegt.Id);

        var geaendert = await service.Update(angelegt.Id, new UpdateMitgliedDto
        {
            AmtIds = Feld<List<int>>.Mit([ausbilderAmtId, kassenwartAmtId]),
        });

        Assert.That(geaendert.Aemter.Select(z => z.AmtId), Is.EquivalentTo(new[] { ausbilderAmtId, kassenwartAmtId }));

        // Die schon vorhandene Zuordnung wurde NICHT neu angelegt - sie traegt noch ihre
        // alte Id. Ein Loeschen-und-neu-Anlegen faende der Test oben nicht.
        var jetzt = await db.MitgliedAemter.Where(z => z.MitgliedId == angelegt.Id).ToListAsync();
        Assert.That(jetzt.Select(z => z.Id), Does.Contain(vorherigeZeile.Id));
    }

    [Test]
    public async Task Update_mit_leerer_Liste_nimmt_alle_Aemter_weg()
    {
        var angelegt = await service.Create(new CreateMitgliedDto
        {
            Vorname = "Leer", Nachname = "Amt", MitgliedsstatusId = aktivId, AmtIds = [ausbilderAmtId],
        });

        var geaendert = await service.Update(angelegt.Id, new UpdateMitgliedDto { AmtIds = Feld<List<int>>.Mit([]) });

        Assert.That(geaendert.Aemter, Is.Empty);
    }

    /// Weggelassen heisst "nicht anfassen" - der Unterschied zur leeren Liste oben.
    [Test]
    public async Task Update_ohne_AmtIds_laesst_die_Aemter_unberuehrt()
    {
        var angelegt = await service.Create(new CreateMitgliedDto
        {
            Vorname = "Unberuehrt", Nachname = "Amt", MitgliedsstatusId = aktivId, AmtIds = [ausbilderAmtId],
        });

        var geaendert = await service.Update(angelegt.Id, new UpdateMitgliedDto { Vorname = Feld<string>.Mit("Neu") });

        Assert.That(geaendert.Aemter.Select(z => z.AmtId), Is.EqualTo(new[] { ausbilderAmtId }));
    }

    [Test]
    public void Eine_erfundene_Amt_Id_ergibt_400()
    {
        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Create(new CreateMitgliedDto
        {
            Vorname = "Falsch", Nachname = "Amt", MitgliedsstatusId = aktivId, AmtIds = [999999],
        }))!;
        Assert.That(fehler.StatusCode, Is.EqualTo(400));
    }

    /// Der Fall, den ein blosser Fremdschluessel NICHT faengt: Die Id existiert als
    /// Stammdatenwert, gehoert aber in eine andere Kategorie. Fachlich waere ein Register
    /// als Amt Unsinn, datenbanktechnisch ginge es glatt durch.
    [Test]
    public void Ein_Stammdatenwert_aus_einer_anderen_Kategorie_ist_kein_Amt()
    {
        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Create(new CreateMitgliedDto
        {
            Vorname = "Register", Nachname = "AlsAmt", MitgliedsstatusId = aktivId, AmtIds = [anredeId],
        }))!;
        Assert.That(fehler.StatusCode, Is.EqualTo(400));
    }

    [Test]
    public void Eine_erfundene_Probenreihen_Id_ergibt_400()
    {
        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Create(new CreateMitgliedDto
        {
            Vorname = "Falsch", Nachname = "Reihe", MitgliedsstatusId = aktivId, ProbenreihenIds = [999999],
        }))!;
        Assert.That(fehler.StatusCode, Is.EqualTo(400));
    }
}
