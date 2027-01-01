using Fortissimo.Api.Common;
using Fortissimo.Api.Dateianhaenge;
using Fortissimo.Api.Pdf;
using Fortissimo.Api.Stammblaetter;
using Fortissimo.Api.Statistik;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Api.Vereinsdaten;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using UglyToad.PdfPig;

namespace Fortissimo.Api.Tests.Stammblaetter;

/// <summary>
/// Das Mitgliedsstammblatt trägt verbundene Daten, die am Bildschirm über mehrere Reiter
/// verteilt sind - Ämter, Probenreihen, Instrumente, Ausrüstung. Geprüft wird deshalb am
/// **erzeugten PDF** (PdfPig), nicht an einer Zwischenform: Dass der Dienst die Daten
/// lädt, nützt nichts, wenn sie nicht auf dem Blatt landen.
///
/// Zweck ist die Übersicht für die Vereinsarbeit, nicht die Datenauskunft nach Art. 15
/// DSGVO (Entscheidung des Nutzers vom 2026-09-16) - deshalb prüfen die Tests unten auch,
/// was NICHT darauf steht.
/// </summary>
public class StammblaetterServiceTests
{
    private FortissimoDbContext db = null!;
    private StammblaetterService service = null!;
    private Testdatenbank datenbank = null!;
    private int aktivId, terminartId;

    [OneTimeSetUp]
    public async Task EinmalSetup()
    {
        datenbank = await Testdatenbank.Anlegen("stammblaetter");
        PdfSchriften.Registrieren();
    }

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        aktivId = (await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "mitgliedsstatus" && w.Wert == "aktiv")).Id;
        var terminart = new Terminart { Wert = "Auftritt" };
        db.Terminarten.Add(terminart);
        await db.SaveChangesAsync();
        terminartId = terminart.Id;

        var konfig = TestKonfiguration.Mit();
        var dateianhaenge = new DateianhaengeService(new DateianhaengeRepository(db), new SpeicherFake(), konfig, db);
        var vereinsdaten = new VereinsdatenService(new VereinsdatenRepository(db), konfig, dateianhaenge, NullLogger<VereinsdatenService>.Instance);
        service = new StammblaetterService(db, vereinsdaten, new StatistikService(db), new PdfService());
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    /// Fixture-Regel: kein Feld trägt den Wert eines leeren Formulars - der Name ist
    /// unverwechselbar, die Nummer keine 1, das Datum kein heutiges.
    /// `nummer` ist ein Parameter, weil `Mitglied_mitgliedsnummer_key` UNIQUE ist - zwei
    /// Mitglieder mit derselben Nummer scheitern beim Speichern.
    private async Task<Mitglied> NeuesMitglied(string vorname = "Anna", string nachname = "Wechsler", string nummer = "042")
    {
        var m = new Mitglied
        {
            Vorname = vorname, Nachname = nachname, MitgliedsstatusId = aktivId,
            Mitgliedsnummer = nummer, Geburtsdatum = new DateTime(1998, 3, 14),
            Strasse = "Domshof 1", Plz = "28195", Ort = "Bremen",
            Telefon = "0421 123456", Email = "anna@example.de",
            Eintrittsdatum = new DateTime(2015, 5, 1), NimmtAnSpielterminenTeil = true,
        };
        db.Mitglieder.Add(m);
        await db.SaveChangesAsync();
        return m;
    }

    private static string TextVon(byte[] pdf)
    {
        using var doc = PdfDocument.Open(pdf);
        return string.Join(" ", doc.GetPages().Select(s => s.Text));
    }

    private static int SeitenVon(byte[] pdf)
    {
        using var doc = PdfDocument.Open(pdf);
        return doc.NumberOfPages;
    }

    [Test]
    public async Task Das_Blatt_traegt_Name_Nummer_und_Anschrift()
    {
        var m = await NeuesMitglied();

        var text = TextVon(await service.MitgliederStammblaetter([m.Id]));

        Assert.Multiple(() =>
        {
            Assert.That(text, Does.Contain("Anna Wechsler"));
            Assert.That(text, Does.Contain("042"), "die Mitgliedsnummer");
            Assert.That(text, Does.Contain("Domshof 1"));
            Assert.That(text, Does.Contain("anna@example.de"));
        });
    }

    /// **Der Kern:** Die verbundenen Daten, die am Bildschirm über mehrere Reiter verteilt
    /// sind, stehen auf einem Blatt - genau das war der Wunsch („mit den Informationen der
    /// Ämter, Proben, Terminzusagen etc.").
    ///
    /// SABOTAGE: In `StammblaetterService.MitgliedBlatt` einen der Abschnitte weglassen -
    /// dann fehlt der zugehörige Wert im PDF.
    [Test]
    public async Task Das_Blatt_traegt_die_verbundenen_Daten()
    {
        var m = await NeuesMitglied();

        // Das vorhandene Amt aus dem Seed nehmen, nicht ein zweites gleichnamiges anlegen:
        // `StammdatenWert_kategorieId_wert_key` ist UNIQUE.
        var amt = await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "aemter" && w.Wert == "Kassenwart");
        var probenreihe = await db.Probenreihen.FirstAsync();
        var typ = new Instrumententyp { Wert = "Sopran-Flöte" };
        db.Instrumententypen.Add(typ);
        var vortragsart = await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "vortragsarten" && w.Wert == "Marsch");
        var ausruestungstyp = await db.StammdatenWerte.FirstAsync(w => w.Kategorie.Key == "ausruestungstypen" && w.Wert == "Uniformjacke");
        await db.SaveChangesAsync();

        db.MitgliedAemter.Add(new MitgliedAmt { MitgliedId = m.Id, AmtId = amt.Id });
        db.MitgliedProbenreihen.Add(new MitgliedProbenreihe { MitgliedId = m.Id, ProbenreiheId = probenreihe.Id });
        db.Instrumentenzuordnungen.Add(new Instrumentenzuordnung
        { MitgliedId = m.Id, InstrumententypId = typ.Id, VortragsartId = vortragsart.Id, Stimme = 1 });
        db.Ausruestungsgegenstaende.Add(new Ausruestungsgegenstand
        {
            AusruestungstypId = ausruestungstyp.Id, AusgegebenAnMitgliedId = m.Id,
            Inventarnummer = "0815", Ausgabedatum = new DateTime(2019, 3, 12), CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var text = TextVon(await service.MitgliederStammblaetter([m.Id]));

        Assert.Multiple(() =>
        {
            Assert.That(text, Does.Contain("Kassenwart"), "Ämter");
            Assert.That(text, Does.Contain(probenreihe.Wert), "Probenreihen");
            Assert.That(text, Does.Contain("Sopran-Flöte"), "Instrumente");
            Assert.That(text, Does.Contain("Uniformjacke").And.Contain("0815"), "ausgegebene Ausrüstung");
        });
    }

    /// Ein Abschnitt ohne Inhalt wird weggelassen - eine Überschrift „Ämter" über nichts
    /// sagt weniger als gar keine. Das ersetzt die ursprünglich geplanten Ankreuzfelder.
    [Test]
    public async Task Leere_Abschnitte_erscheinen_nicht()
    {
        var m = await NeuesMitglied();

        var text = TextVon(await service.MitgliederStammblaetter([m.Id]));

        Assert.Multiple(() =>
        {
            Assert.That(text, Does.Not.Contain("Ämter"), "das Mitglied hat keines");
            Assert.That(text, Does.Not.Contain("Erziehungsberechtigte"), "und ist volljährig");
            Assert.That(text, Does.Contain("Mitgliedschaft"), "die gefüllten Abschnitte stehen aber da");
        });
    }

    /// Zweck ist die Vereinsarbeit, nicht die Datenauskunft: Kontoangaben gehören zur
    /// Kontoverwaltung und stehen bewusst nicht auf dem Blatt.
    [Test]
    public async Task Das_Blatt_traegt_keine_Kontoangaben()
    {
        var m = await NeuesMitglied();

        var text = TextVon(await service.MitgliederStammblaetter([m.Id]));

        Assert.That(text, Does.Not.Contain("Benachrichtigung"));
    }

    /// **Einer, eine Auswahl, alle** ist nur die Zahl der Ids - je Datensatz ein Blatt.
    [Test]
    public async Task Mehrere_Mitglieder_ergeben_mehrere_Blaetter()
    {
        var a = await NeuesMitglied("Anna", "Wechsler");
        var b = await NeuesMitglied("Bert", "Treu", "043");

        var pdf = await service.MitgliederStammblaetter([a.Id, b.Id]);

        Assert.Multiple(() =>
        {
            Assert.That(SeitenVon(pdf), Is.EqualTo(2));
            Assert.That(TextVon(pdf), Does.Contain("Anna Wechsler").And.Contain("Bert Treu"));
        });
    }

    /// Gedruckt wird in der Reihenfolge der übergebenen Ids: Wer eine sortierte Liste
    /// druckt, erwartet sie in derselben Folge - nicht in der der Datenbank.
    [Test]
    public async Task Die_Reihenfolge_der_Ids_bleibt_erhalten()
    {
        var a = await NeuesMitglied("Anna", "Wechsler");
        var b = await NeuesMitglied("Bert", "Treu", "043");

        using var doc = PdfDocument.Open(await service.MitgliederStammblaetter([b.Id, a.Id]));

        Assert.That(doc.GetPage(1).Text, Does.Contain("Bert Treu"), "die zuerst genannte Id steht vorn");
    }

    [Test]
    public void Ohne_gefundenen_Datensatz_gibt_es_kein_leeres_PDF() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.MitgliederStammblaetter([9999]))!.StatusCode,
            Is.EqualTo(404));

    /// Das Kundenblatt trägt die Auftrittsliste - ausdrücklich anders als beim Mitglied
    /// (Nutzer am 2026-09-16: „nimm die auftrittsliste beim kunden mit rein").
    [Test]
    public async Task Das_Kundenblatt_traegt_die_Auftrittsliste()
    {
        var kunde = new Kunde { Name = "Musterfirma GmbH", Ansprechpartner = "Frau Muster", CreatedAt = DateTime.UtcNow };
        db.Kunden.Add(kunde);
        await db.SaveChangesAsync();
        db.Termine.Add(new Termin
        {
            Bezeichnung = "Stadtfest Bremen", Datum = new DateTime(2026, 9, 12),
            TerminartId = terminartId, KundeId = kunde.Id, PreisCent = 64200, Status = TerminStatus.DURCHGEFUEHRT,
        });
        await db.SaveChangesAsync();

        var text = TextVon(await service.KundenStammblaetter([kunde.Id]));

        Assert.Multiple(() =>
        {
            Assert.That(text, Does.Contain("Musterfirma GmbH"));
            Assert.That(text, Does.Contain("Stadtfest Bremen"), "die Auftrittsliste");
            Assert.That(text, Does.Contain("642,00"), "mit Preis");
        });
    }

    /// <summary>
    /// **Ein gut gefülltes Stammblatt passt auf EIN Blatt.**
    ///
    /// Beim ersten Lauf standen vier Zeilen allein auf Seite zwei - bei „alle Mitglieder"
    /// verdoppelt das den Stapel. Der Test hält den Abstand fest: Wer künftig einen
    /// Abschnitt ergänzt, merkt hier, dass der Platz knapp wird, statt es erst am Drucker
    /// zu sehen.
    ///
    /// Er erzwingt nichts für Ausnahmefälle - wer sehr viele Ämter und viel Ausrüstung
    /// hat, bekommt lieber eine zweite Seite als abgeschnittene Angaben.
    /// </summary>
    [Test]
    public async Task Ein_gefuelltes_Stammblatt_passt_auf_eine_Seite()
    {
        var m = await NeuesMitglied();
        m.Jackengroesse = await db.StammdatenWerte.FirstAsync(w => w.Kategorie.Key == "jackengroessen");
        m.Hosengroesse = await db.StammdatenWerte.FirstAsync(w => w.Kategorie.Key == "hosengroessen");
        m.Register = await db.StammdatenWerte.FirstAsync(w => w.Kategorie.Key == "register-stimmlagen");
        m.Anrede = await db.StammdatenWerte.FirstAsync(w => w.Kategorie.Key == "anreden");
        m.Geschlecht = await db.StammdatenWerte.FirstAsync(w => w.Kategorie.Key == "geschlecht");

        var amt = await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "aemter" && w.Wert == "Kassenwart");
        var typ = new Instrumententyp { Wert = "Sopran-Flöte" };
        db.Instrumententypen.Add(typ);
        var marsch = await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "vortragsarten" && w.Wert == "Marsch");
        var konzert = await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "vortragsarten" && w.Wert == "Konzert");
        var ausruestungstyp = await db.StammdatenWerte.FirstAsync(w => w.Kategorie.Key == "ausruestungstypen");
        await db.SaveChangesAsync();

        db.MitgliedAemter.Add(new MitgliedAmt { MitgliedId = m.Id, AmtId = amt.Id });
        foreach (var probenreihe in await db.Probenreihen.ToListAsync())
            db.MitgliedProbenreihen.Add(new MitgliedProbenreihe { MitgliedId = m.Id, ProbenreiheId = probenreihe.Id });
        db.Instrumentenzuordnungen.AddRange(
            new Instrumentenzuordnung { MitgliedId = m.Id, InstrumententypId = typ.Id, VortragsartId = marsch.Id, Stimme = 1 },
            new Instrumentenzuordnung { MitgliedId = m.Id, InstrumententypId = typ.Id, VortragsartId = konzert.Id, Stimme = 2 });
        db.Ausruestungsgegenstaende.Add(new Ausruestungsgegenstand
        {
            AusruestungstypId = ausruestungstyp.Id, AusgegebenAnMitgliedId = m.Id,
            Inventarnummer = "0815", Ausgabedatum = new DateTime(2019, 3, 12), CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var pdf = await service.MitgliederStammblaetter([m.Id]);

        Assert.That(SeitenVon(pdf), Is.EqualTo(1),
            "ein Mitglied mit Amt, zwei Instrumenten, beiden Probenreihen, Ausrüstung und Größen passt auf ein Blatt");
    }

}
