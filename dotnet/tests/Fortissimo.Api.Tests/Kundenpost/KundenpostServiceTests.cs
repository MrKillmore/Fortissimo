using Fortissimo.Api.Common;
using Fortissimo.Api.Dateianhaenge;
using Fortissimo.Api.Kundenpost;
using Fortissimo.Api.Mail;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Kundenpost;
using Microsoft.EntityFrameworkCore;
// Namensalias noetig: "Fortissimo.Api.Tests" enthaelt selbst einen Unternamensraum "Mail"
// (Tests/Mail/MailVersandTests.cs), der beim unqualifizierten Zugriff ueberall unterhalb
// von Fortissimo.Api.Tests den gleichnamigen Typ verdeckt (CS0118, siehe Fakes.cs).
using MailNachricht = Fortissimo.Api.Mail.Mail;

namespace Fortissimo.Api.Tests.Kundenpost;

// Portiert aus kundenpost.service.spec.ts (Prisma/DateianhaengeService dort gemockt) -
// hier gegen eine echte Datenbank mit SpeicherFake/MailFake und dem echten
// DateianhaengeService, analog zu KundenpostService selbst (kein eigenes Repository).
public class KundenpostServiceTests
{
    private FortissimoDbContext db = null!;
    private SpeicherFake speicher = null!;
    private MailFake mail = null!;
    private KundenpostService service = null!;
    private int terminartId;
    private int kategorieId;

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("kundenpost");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        kategorieId = (await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "dateikategorien" && w.Wert == "Dokument")).Id;

        var terminart = new Terminart { Wert = "Auftritt" };
        db.Terminarten.Add(terminart);
        await db.SaveChangesAsync();
        terminartId = terminart.Id;

        speicher = new SpeicherFake();
        mail = new MailFake();
        var dateianhaenge = new DateianhaengeService(new DateianhaengeRepository(db), speicher, TestKonfiguration.Mit(), db);
        service = new KundenpostService(db, mail, dateianhaenge, TestKonfiguration.Mit());
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    private async Task<Kunde> NeuerKunde(string? email = "kunde@example.de", string? ansprechpartner = "Frau Meier")
    {
        var k = new Kunde { Name = "Stadt Bremen", Email = email, Ansprechpartner = ansprechpartner };
        db.Kunden.Add(k);
        await db.SaveChangesAsync();
        return k;
    }

    private async Task<Termin> NeuerTermin(int? kundeId, string bezeichnung = "Frühlingsfest")
    {
        var t = new Termin { Bezeichnung = bezeichnung, Datum = new DateTime(2026, 6, 14), TerminartId = terminartId, KundeId = kundeId };
        db.Termine.Add(t);
        await db.SaveChangesAsync();
        return t;
    }

    private async Task<int> NeuesDateianhang(byte[] inhalt, string dateiname = "spielauftrag.pdf", string mimeType = "application/pdf")
    {
        var storageKey = Guid.NewGuid().ToString();
        speicher.Objekte[storageKey] = (inhalt, mimeType);
        var d = new Dateianhang { Dateiname = dateiname, MimeType = mimeType, GroesseBytes = inhalt.Length, StorageKey = storageKey, KategorieId = kategorieId };
        db.Dateianhaenge.Add(d);
        await db.SaveChangesAsync();
        return d.Id;
    }

    private async Task<int> NeuerSpielauftrag(int terminId, SpielauftragStatus status = SpielauftragStatus.ERSTELLT, int? dateianhangId = null)
    {
        var s = new Spielauftrag { TerminId = terminId, Status = status, DateianhangId = dateianhangId };
        db.Spielauftraege.Add(s);
        await db.SaveChangesAsync();
        return s.Id;
    }

    private async Task<int> NeueRechnung(int terminId, int? dateianhangId = null)
    {
        var r = new Rechnung { TerminId = terminId, BruttoCent = 50000, SteuersatzProzent = 7, SteuerbetragCent = 3271, Status = RechnungStatus.OFFEN, DateianhangId = dateianhangId };
        db.Rechnungen.Add(r);
        await db.SaveChangesAsync();
        return r.Id;
    }

    // --- entwurfSpielauftrag ---

    [Test]
    public async Task Entwurf_schlaegt_Empfaenger_Betreff_und_Text_vor()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(kunde.Id);
        var spielauftragId = await NeuerSpielauftrag(termin.Id);

        var entwurf = await service.EntwurfSpielauftrag(spielauftragId);

        Assert.That(entwurf.Empfaenger, Is.EqualTo("kunde@example.de"));
        Assert.That(entwurf.Betreff, Does.Contain("Frühlingsfest"));
        Assert.That(entwurf.Text, Does.Contain("Frau Meier"));
    }

    [Test]
    public async Task Entwurf_spricht_ohne_Ansprechpartner_den_Kunden_allgemein_an()
    {
        var kunde = await NeuerKunde(ansprechpartner: null);
        var termin = await NeuerTermin(kunde.Id);
        var spielauftragId = await NeuerSpielauftrag(termin.Id);

        var entwurf = await service.EntwurfSpielauftrag(spielauftragId);

        Assert.That(entwurf.Text, Does.Contain("Sehr geehrte Damen und Herren"));
    }

    [Test]
    public void Entwurf_meldet_einen_unbekannten_Vorgang_als_nicht_gefunden() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.EntwurfSpielauftrag(99))!.StatusCode, Is.EqualTo(404));

    [Test]
    public async Task Entwurf_sagt_deutlich_wenn_beim_Kunden_keine_Adresse_hinterlegt_ist()
    {
        var kunde = await NeuerKunde(email: null);
        var termin = await NeuerTermin(kunde.Id);
        var spielauftragId = await NeuerSpielauftrag(termin.Id);

        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.EntwurfSpielauftrag(spielauftragId))!.StatusCode, Is.EqualTo(400));
    }

    [Test]
    public async Task Entwurf_meldet_400_wenn_dem_Termin_kein_Kunde_zugeordnet_ist()
    {
        var termin = await NeuerTermin(null);
        var spielauftragId = await NeuerSpielauftrag(termin.Id);

        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.EntwurfSpielauftrag(spielauftragId))!.StatusCode, Is.EqualTo(400));
    }

    // --- sendeSpielauftrag ---

    [Test]
    public async Task Sende_Spielauftrag_verschickt_das_abgelegte_PDF_als_Anhang()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(kunde.Id);
        var dateianhangId = await NeuesDateianhang("%PDF-1.4 test"u8.ToArray());
        var spielauftragId = await NeuerSpielauftrag(termin.Id, dateianhangId: dateianhangId);

        await service.SendeSpielauftrag(spielauftragId, new SendeKundenpostDto { Betreff = "B", Text = "T" });

        Assert.That(mail.Gesendet, Has.Count.EqualTo(1));
        var gesendet = mail.Gesendet[0];
        Assert.That(gesendet.An, Is.EqualTo("kunde@example.de"));
        Assert.That(gesendet.Betreff, Is.EqualTo("B"));
        Assert.That(gesendet.Text, Is.EqualTo("T"));
        Assert.That(gesendet.Anhang!.Dateiname, Is.EqualTo("spielauftrag.pdf"));
        Assert.That(gesendet.Anhang!.MimeType, Is.EqualTo("application/pdf"));
        Assert.That(System.Text.Encoding.UTF8.GetString(gesendet.Anhang!.Inhalt), Is.EqualTo("%PDF-1.4 test"));
    }

    [Test]
    public async Task Sende_Spielauftrag_vermerkt_Zeitpunkt_und_Adresse_und_setzt_Status_auf_versendet()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(kunde.Id);
        var dateianhangId = await NeuesDateianhang("x"u8.ToArray());
        var spielauftragId = await NeuerSpielauftrag(termin.Id, dateianhangId: dateianhangId);

        await service.SendeSpielauftrag(spielauftragId, new SendeKundenpostDto { Betreff = "B", Text = "T" });

        var s = await db.Spielauftraege.AsNoTracking().SingleAsync(x => x.Id == spielauftragId);
        Assert.That(s.VersendetAm, Is.Not.Null);
        Assert.That(s.VersendetAn, Is.EqualTo("kunde@example.de"));
        Assert.That(s.Status, Is.EqualTo(SpielauftragStatus.VERSENDET));
    }

    [Test]
    public async Task Sende_Spielauftrag_laesst_einen_bereits_unterschriebenen_Auftrag_nicht_auf_versendet_zurueckfallen()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(kunde.Id);
        var dateianhangId = await NeuesDateianhang("x"u8.ToArray());
        var spielauftragId = await NeuerSpielauftrag(termin.Id, SpielauftragStatus.UNTERSCHRIEBEN, dateianhangId);

        await service.SendeSpielauftrag(spielauftragId, new SendeKundenpostDto { Betreff = "B", Text = "T" });

        var s = await db.Spielauftraege.AsNoTracking().SingleAsync(x => x.Id == spielauftragId);
        Assert.That(s.Status, Is.EqualTo(SpielauftragStatus.UNTERSCHRIEBEN));
    }

    [Test]
    public async Task Sende_Spielauftrag_vermerkt_nichts_wenn_der_Versand_scheitert()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(kunde.Id);
        var dateianhangId = await NeuesDateianhang("x"u8.ToArray());
        var spielauftragId = await NeuerSpielauftrag(termin.Id, dateianhangId: dateianhangId);
        var werfendeMail = new WerfendeMailFake();

        var dienstMitWerfenderMail = new KundenpostService(db, werfendeMail, new DateianhaengeService(new DateianhaengeRepository(db), speicher, TestKonfiguration.Mit(), db), TestKonfiguration.Mit());
        Assert.That(Assert.ThrowsAsync<InvalidOperationException>(
            () => dienstMitWerfenderMail.SendeSpielauftrag(spielauftragId, new SendeKundenpostDto { Betreff = "B", Text = "T" }))!.Message, Is.EqualTo("SMTP weg"));

        var s = await db.Spielauftraege.AsNoTracking().SingleAsync(x => x.Id == spielauftragId);
        Assert.That(s.VersendetAm, Is.Null);
    }

    [Test]
    public async Task Sende_Spielauftrag_meldet_ein_fehlendes_PDF_verstaendlich_statt_eine_leere_Mail_zu_schicken()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(kunde.Id);
        var spielauftragId = await NeuerSpielauftrag(termin.Id, dateianhangId: null);

        Assert.That(Assert.ThrowsAsync<HttpFehler>(
            () => service.SendeSpielauftrag(spielauftragId, new SendeKundenpostDto { Betreff = "B", Text = "T" }))!.StatusCode, Is.EqualTo(404));
        Assert.That(mail.Gesendet, Is.Empty);
    }

    // --- sendeRechnung ---

    [Test]
    public async Task Sende_Rechnung_verschickt_die_Rechnung_und_vermerkt_den_Versand_ohne_Statuswechsel()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(kunde.Id);
        var dateianhangId = await NeuesDateianhang("%PDF-1.4 test"u8.ToArray(), "rechnung.pdf");
        var rechnungId = await NeueRechnung(termin.Id, dateianhangId);

        await service.SendeRechnung(rechnungId, new SendeKundenpostDto { Betreff = "B", Text = "T" });

        Assert.That(mail.Gesendet, Has.Count.EqualTo(1));
        var r = await db.Rechnungen.AsNoTracking().SingleAsync(x => x.Id == rechnungId);
        Assert.That(r.VersendetAm, Is.Not.Null);
        Assert.That(r.VersendetAn, Is.EqualTo("kunde@example.de"));
        // Kein Statuswechsel: Der Rechnungsstatus sagt, ob bezahlt wurde - nicht, ob verschickt wurde.
        Assert.That(r.Status, Is.EqualTo(RechnungStatus.OFFEN));
    }

    private sealed class WerfendeMailFake : IMailVersand
    {
        public Task Sende(MailNachricht mail) => throw new InvalidOperationException("SMTP weg");
        public Task SendePasswortReset(string empfaenger, string link) => Task.CompletedTask;
    }

    // --- Pflegbare Mailtexte (v3.1.15) ------------------------------------------------
    //
    // Bis dahin standen Betreff und Text fest im Code. Der Nutzer am 2026-09-16: „der
    // mailtext für den spielauftragsversand und den rechnungsversand [muss] geändert
    // werden können - im bereich vereinsdaten".

    private async Task VorlageMit(Dokumentart art, string? betreff, string? text)
    {
        db.Druckvorlagen.Add(new Druckvorlage { Dokumentart = art, MailBetreff = betreff, MailText = text });
        await db.SaveChangesAsync();
    }

    /// **Der Kern:** Was in den Vereinsdaten steht, geht auch hinaus.
    ///
    /// SABOTAGE: In `KundenpostService.Entwurf` immer den Standardtext nehmen - dann steht
    /// der eingebaute Wortlaut da statt des gepflegten.
    [Test]
    public async Task Der_gepflegte_Mailtext_wird_verwendet()
    {
        await VorlageMit(Dokumentart.SPIELAUFTRAG, "Ihr Auftritt: {termin}", "Hallo {kunde}, am {datum} ist es soweit.");
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(kunde.Id);
        var id = await NeuerSpielauftrag(termin.Id);

        var entwurf = await service.EntwurfSpielauftrag(id);

        Assert.Multiple(() =>
        {
            Assert.That(entwurf.Betreff, Is.EqualTo("Ihr Auftritt: Frühlingsfest"));
            Assert.That(entwurf.Text, Is.EqualTo("Hallo Stadt Bremen, am 14.06.2026 ist es soweit."));
        });
    }

    /// Ohne gepflegte Vorlage bleibt es beim eingebauten Text - eine leere Mail an einen
    /// Kunden wäre schlimmer als eine unveränderte.
    [Test]
    public async Task Ohne_Vorlage_gilt_der_Standardtext()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(kunde.Id);
        var id = await NeuerSpielauftrag(termin.Id);

        var entwurf = await service.EntwurfSpielauftrag(id);

        Assert.Multiple(() =>
        {
            Assert.That(entwurf.Betreff, Is.EqualTo("Spielauftrag: Frühlingsfest am 14.06.2026"));
            Assert.That(entwurf.Text, Does.Contain("anbei erhalten Sie den Spielauftrag"));
        });
    }

    /// Dasselbe, wenn jemand das Feld leert: `""` ist keine Vorlage.
    [Test]
    public async Task Eine_geleerte_Vorlage_faellt_auf_den_Standardtext_zurueck()
    {
        await VorlageMit(Dokumentart.SPIELAUFTRAG, "   ", "");
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(kunde.Id);
        var id = await NeuerSpielauftrag(termin.Id);

        var entwurf = await service.EntwurfSpielauftrag(id);

        Assert.That(entwurf.Betreff, Is.EqualTo("Spielauftrag: Frühlingsfest am 14.06.2026"));
    }

    /// Die Rechnungsnummer ist nur bei der Rechnung einsetzbar - und sie steht dort auch
    /// wirklich zur Verfügung.
    [Test]
    public async Task Die_Rechnung_kann_ihre_Nummer_einsetzen()
    {
        await VorlageMit(Dokumentart.RECHNUNG, "Rechnung {rechnungsnummer}", "Betrag zu {termin}");
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(kunde.Id);
        var r = new Rechnung
        {
            TerminId = termin.Id, Rechnungsnummer = $"{termin.Id}001",
            BruttoCent = 50000, SteuersatzProzent = 7, SteuerbetragCent = 3271, Status = RechnungStatus.OFFEN,
        };
        db.Rechnungen.Add(r);
        await db.SaveChangesAsync();

        var entwurf = await service.EntwurfRechnung(r.Id);

        Assert.That(entwurf.Betreff, Is.EqualTo($"Rechnung {termin.Id}001"));
    }

    /// **Ein vertippter Platzhalter bleibt stehen.** Absicht: Der Benutzer sieht den
    /// Entwurf vor dem Senden und kann ihn richtigstellen. Würde er still entfernt, ginge
    /// eine Mail mit einer Lücke hinaus, und niemand wüsste warum.
    [Test]
    public async Task Ein_unbekannter_Platzhalter_bleibt_sichtbar_stehen()
    {
        await VorlageMit(Dokumentart.SPIELAUFTRAG, "Betreff", "Am {termine} geht es los.");
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(kunde.Id);
        var id = await NeuerSpielauftrag(termin.Id);

        var entwurf = await service.EntwurfSpielauftrag(id);

        Assert.That(entwurf.Text, Is.EqualTo("Am {termine} geht es los."));
    }

}
