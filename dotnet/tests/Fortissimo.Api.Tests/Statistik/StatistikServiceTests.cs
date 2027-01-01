using Fortissimo.Api.Common;
using Fortissimo.Api.Statistik;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Statistik;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Statistik;

/// <summary>
/// StatistikService selbst laedt nur (findMany/Include, wie statistik.service.ts) und bildet
/// auf die Eingabeform der reinen Berechnungsfunktionen ab - die Fachregeln sind bereits
/// vollstaendig ueber die *Tests fuer StatistikTermine/-Zuverlaessigkeit/-Probenplanung/
/// -Mitglied/-Kunde abgedeckt (siehe dort). Diese Klasse prueft deshalb vor allem die
/// Ladelogik selbst: Includes, Filter (fuerStatistik, Status-Mengen, kundeId/mitgliedId) und
/// die drei direkt hier implementierten Auswertungen (Mitglieder/Ausruestung/Notenarchiv,
/// portiert aus statistik.service.spec.ts).
/// </summary>
public class StatistikServiceTests
{
    private FortissimoDbContext db = null!;
    private StatistikService service = null!;
    private int aktivId, passivId, ausgetretenId, kontaktId;
    private int probenreiheId;

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("statistik");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();

        var stati = await db.StammdatenWerte.Where(w => w.Kategorie.Key == "mitgliedsstatus").ToListAsync();
        aktivId = stati.Single(w => w.Wert == "aktiv").Id;
        passivId = stati.Single(w => w.Wert == "passiv").Id;
        ausgetretenId = stati.Single(w => w.Wert == "ausgetreten").Id;
        kontaktId = stati.Single(w => w.Wert == "Kontakt/kein Mitglied").Id;
        probenreiheId = (await db.Probenreihen.SingleAsync(p => p.Wert == "Hauptprobe")).Id;

        service = new StatistikService(db);
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    private Mitglied NeuesMitglied(string vorname, string nachname, int mitgliedsstatusId, bool nimmtTeil = true, DateTime? eintritt = null, DateTime? austritt = null)
    {
        var m = new Mitglied
        {
            Vorname = vorname, Nachname = nachname, MitgliedsstatusId = mitgliedsstatusId,
            NimmtAnSpielterminenTeil = nimmtTeil, Eintrittsdatum = eintritt, Austrittsdatum = austritt,
            CreatedAt = DateTime.UtcNow,
        };
        db.Mitglieder.Add(m);
        return m;
    }

    // --- getMitgliederStatistik (statistik.service.spec.ts) ---

    [Test]
    public async Task Mitglieder_zaehlt_in_den_Verteilungen_nur_wer_an_Spielterminen_teilnimmt()
    {
        NeuesMitglied("Aktiv", "Spieler", aktivId, nimmtTeil: true, eintritt: new DateTime(2010, 1, 1));
        NeuesMitglied("Passiv", "Spieler", passivId, nimmtTeil: false, eintritt: new DateTime(2005, 1, 1));
        await db.SaveChangesAsync();

        var result = await service.GetMitgliederStatistik();

        Assert.That(result.Gesamtanzahl, Is.EqualTo(1));
        // Aber die historische Entwicklung enthaelt beide Eintritte.
        Assert.That(result.MitgliederEntwicklung.Sum(e => e.Eintritte), Is.EqualTo(2));
    }

    [Test]
    public async Task Mitglieder_liefert_null_fuer_die_durchschnittliche_Zugehoerigkeitsdauer_ohne_Eintrittsdaten()
    {
        NeuesMitglied("Ohne", "Eintrittsdatum", kontaktId, nimmtTeil: true);
        await db.SaveChangesAsync();

        // Kontakt/kein Mitglied faellt aus den Verteilungen, zaehlt hier also gar nicht mit -
        // ohne jedes Mitglied mit Eintrittsdatum bleibt der Durchschnitt null.
        var result = await service.GetMitgliederStatistik();

        Assert.That(result.DurchschnittlicheZugehoerigkeitsjahre, Is.Null);
    }

    [Test]
    public async Task Mitglieder_berechnet_die_Entwicklung_als_laufenden_Nettobestand_je_Jahr()
    {
        NeuesMitglied("Anna", "Aktiv", aktivId, nimmtTeil: true, eintritt: new DateTime(2020, 1, 1));
        NeuesMitglied("Bert", "Ausgetreten", ausgetretenId, eintritt: new DateTime(2020, 6, 1), austritt: new DateTime(2021, 1, 1));
        await db.SaveChangesAsync();

        var result = await service.GetMitgliederStatistik();

        Assert.That(result.MitgliederEntwicklung, Has.Some.Matches<Fortissimo.Shared.Statistik.MitgliederEntwicklungEintrag>(e => e.Jahr == 2020 && e.Eintritte == 2 && e.Nettobestand == 2));
        Assert.That(result.MitgliederEntwicklung, Has.Some.Matches<Fortissimo.Shared.Statistik.MitgliederEntwicklungEintrag>(e => e.Jahr == 2021 && e.Austritte == 1 && e.Nettobestand == 1));
    }

    [Test]
    public async Task Mitglieder_ignoriert_Austritte_ohne_erfasstes_Eintrittsdatum()
    {
        NeuesMitglied("Anna", "Aktiv", aktivId, nimmtTeil: true, eintritt: new DateTime(2020, 1, 1));
        NeuesMitglied("Bert", "Ausgetreten", ausgetretenId, austritt: new DateTime(2021, 1, 1)); // kein Eintrittsdatum
        await db.SaveChangesAsync();

        var result = await service.GetMitgliederStatistik();

        Assert.That(result.MitgliederEntwicklung, Is.EqualTo(new List<Fortissimo.Shared.Statistik.MitgliederEntwicklungEintrag> { new(2020, 1, 0, 1) }));
    }

    [Test]
    public async Task Mitglieder_aggregiert_Geschlecht_Register_Instrumententyp_und_Zugehoerigkeitsdauer()
    {
        var register = await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "register-stimmlagen" && w.Wert == "Trommel");
        var geschlecht = await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "geschlecht" && w.Wert == "männlich");
        var instrumententyp = new Instrumententyp { Wert = "Kleine Trommel" };
        var vortragsart = await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "vortragsarten" && w.Wert == "Marsch");
        db.Instrumententypen.Add(instrumententyp);
        var mitglied = NeuesMitglied("Anna", "Aktiv", aktivId, eintritt: new DateTime(2020, 1, 1));
        mitglied.RegisterId = register.Id;
        mitglied.GeschlechtId = geschlecht.Id;
        await db.SaveChangesAsync();
        db.Instrumentenzuordnungen.Add(new Instrumentenzuordnung { MitgliedId = mitglied.Id, InstrumententypId = instrumententyp.Id, VortragsartId = vortragsart.Id, Stimme = 1 });
        await db.SaveChangesAsync();

        var result = await service.GetMitgliederStatistik();

        Assert.That(result.RegisterVerteilung, Does.Contain(new Fortissimo.Shared.Statistik.VerteilungsEintrag("Trommel", 1)));
        Assert.That(result.InstrumenteJeVortragsart.Single(a => a.Vortragsart == "Marsch").Verteilung,
            Does.Contain(new Fortissimo.Shared.Statistik.VerteilungsEintrag("Kleine Trommel", 1)));
        Assert.That(result.Geschlechterverteilung, Does.Contain(new Fortissimo.Shared.Statistik.VerteilungsEintrag("männlich", 1)));
        Assert.That(result.DurchschnittlicheZugehoerigkeitsjahre, Is.Not.Null);
    }

    /// **Der Kern des Befundes vom 2026-09-16.** Eine Person spielt im Marsch Floete und im
    /// Konzert Marimba. Bis v3.1.10 lief EINE Schleife ueber alle Zuordnungen - diese Person
    /// stand damit zweimal in der Verteilung, und die Summe der Balken war hoeher als die
    /// Mitgliederzahl. Am echten Bestand: 62 Anteile fuer 31 Mitglieder.
    ///
    /// SABOTAGE: In `StatistikService` die Verteilung wieder flach ueber
    /// `mitglieder.SelectMany(m =&gt; m.Instrumentenzuordnung)` zaehlen - dann steht das
    /// Mitglied in beiden Listen mit derselben Zahl und die Summen stimmen nicht mehr.
    [Test]
    public async Task Mitglieder_zaehlt_eine_Person_je_Vortragsart_nur_einmal()
    {
        var floete = new Instrumententyp { Wert = "Flöte" };
        var marimba = new Instrumententyp { Wert = "Marimba" };
        db.Instrumententypen.AddRange(floete, marimba);
        var marsch = await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "vortragsarten" && w.Wert == "Marsch");
        var konzert = await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "vortragsarten" && w.Wert == "Konzert");
        var wechsler = NeuesMitglied("Anna", "Wechsler", aktivId);
        var treuer = NeuesMitglied("Bert", "Treu", aktivId);
        var ohne = NeuesMitglied("Cara", "Ohne", aktivId);
        await db.SaveChangesAsync();

        db.Instrumentenzuordnungen.AddRange(
            // Anna wechselt das Instrument - genau der Fall, der frueher doppelt zaehlte.
            new Instrumentenzuordnung { MitgliedId = wechsler.Id, InstrumententypId = floete.Id, VortragsartId = marsch.Id, Stimme = 1 },
            new Instrumentenzuordnung { MitgliedId = wechsler.Id, InstrumententypId = marimba.Id, VortragsartId = konzert.Id, Stimme = 1 },
            // Bert spielt ueberall dasselbe - auch er zaehlte frueher zweimal.
            new Instrumentenzuordnung { MitgliedId = treuer.Id, InstrumententypId = floete.Id, VortragsartId = marsch.Id, Stimme = 2 },
            new Instrumentenzuordnung { MitgliedId = treuer.Id, InstrumententypId = floete.Id, VortragsartId = konzert.Id, Stimme = 2 });
        // Cara hat gar keine Zuordnung und fiel frueher voellig heraus.
        await db.SaveChangesAsync();

        var result = await service.GetMitgliederStatistik();
        var imMarsch = result.InstrumenteJeVortragsart.Single(a => a.Vortragsart == "Marsch").Verteilung;
        var imKonzert = result.InstrumenteJeVortragsart.Single(a => a.Vortragsart == "Konzert").Verteilung;

        Assert.Multiple(() =>
        {
            Assert.That(imMarsch, Is.EqualTo(new[]
            {
                new VerteilungsEintrag("Flöte", 2),
                new VerteilungsEintrag(InstrumenteJeVortragsart.OhneZuordnung, 1),
            }).AsCollection, "im Marsch spielen beide Flöte, Cara nichts");
            Assert.That(imKonzert, Is.EqualTo(new[]
            {
                new VerteilungsEintrag("Flöte", 1),
                new VerteilungsEintrag("Marimba", 1),
                new VerteilungsEintrag(InstrumenteJeVortragsart.OhneZuordnung, 1),
            }).AsCollection, "im Konzert wechselt Anna auf Marimba");
            // Die eigentliche Gegenprobe: Jede Verteilung summiert sich auf die
            // Mitgliederzahl - nicht auf ein Vielfaches davon.
            Assert.That(imMarsch.Sum(e => e.Anzahl), Is.EqualTo(result.Gesamtanzahl));
            Assert.That(imKonzert.Sum(e => e.Anzahl), Is.EqualTo(result.Gesamtanzahl));
        });
    }

    /// Eine Vortragsart, in der niemand ein Instrument hinterlegt hat, verschwindet nicht -
    /// sie steht mit einem einzigen Balken "ohne Zuordnung" da. Sie wegzulassen behauptete,
    /// es gaebe sie nicht.
    [Test]
    public async Task Mitglieder_zeigt_auch_eine_Vortragsart_ohne_jede_Zuordnung()
    {
        NeuesMitglied("Anna", "Aktiv", aktivId);
        await db.SaveChangesAsync();

        var result = await service.GetMitgliederStatistik();

        Assert.That(result.InstrumenteJeVortragsart.Select(a => a.Vortragsart),
            Does.Contain("Konzert"), "jede aktive Vortragsart bekommt eine Verteilung");
        Assert.That(result.InstrumenteJeVortragsart.Single(a => a.Vortragsart == "Konzert").Verteilung,
            Is.EqualTo(new[] { new VerteilungsEintrag(InstrumenteJeVortragsart.OhneZuordnung, 1) }).AsCollection);
    }

    // --- getAusruestungsStatistik ---

    [Test]
    public async Task Ausruestung_zaehlt_Im_Lager_Ausgegeben_Ausgemustert_und_summiert_je_Typ()
    {
        var typ = await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "ausruestungstypen" && w.Wert == "Uniformjacke");
        var trommel = await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "ausruestungstypen" && w.Wert == "Instrument");
        var mitglied = NeuesMitglied("Anna", "Aktiv", aktivId);
        await db.SaveChangesAsync();

        db.Ausruestungsgegenstaende.AddRange(
            new Ausruestungsgegenstand { AusruestungstypId = typ.Id, AnschaffungspreisCent = 10000, CreatedAt = DateTime.UtcNow },
            new Ausruestungsgegenstand { AusruestungstypId = typ.Id, AnschaffungspreisCent = 12000, AusgegebenAnMitgliedId = mitglied.Id, CreatedAt = DateTime.UtcNow },
            new Ausruestungsgegenstand { AusruestungstypId = trommel.Id, AnschaffungspreisCent = 5000, Ausgemustert = true, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var result = await service.GetAusruestungsStatistik();

        Assert.That(result.Gesamtanzahl, Is.EqualTo(3));
        Assert.That(result.ImLager, Is.EqualTo(1));
        Assert.That(result.Ausgegeben, Is.EqualTo(1));
        Assert.That(result.Ausgemustert, Is.EqualTo(1));
        Assert.That(result.AnschaffungswertGesamtCent, Is.EqualTo(22000));
        Assert.That(result.JeTyp, Is.EqualTo(new List<Fortissimo.Shared.Statistik.AusruestungsTypWert> { new("Uniformjacke", 2, 22000) }));
    }

    // --- getNotenarchivStatistik ---

    [Test]
    public async Task Notenarchiv_aggregiert_Repertoire_Genre_Vortragsart_und_Schwierigkeitsgrad()
    {
        var marsch = await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "vortragsarten" && w.Wert == "Marsch");
        var konzert = await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "vortragsarten" && w.Wert == "Konzert");
        var genreMarsch = await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "notengattungen" && w.Wert == "Marsch");

        db.Musikstuecke.AddRange(
            new Musikstueck { Titel = "A", VortragsartId = marsch.Id, GenreId = genreMarsch.Id, Repertoire = true, Schwierigkeitsgrad = 3, CreatedAt = DateTime.UtcNow },
            new Musikstueck { Titel = "B", VortragsartId = konzert.Id, GenreId = null, Repertoire = false, Schwierigkeitsgrad = null, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var result = await service.GetNotenarchivStatistik();

        Assert.That(result.Gesamtanzahl, Is.EqualTo(2));
        Assert.That(result.RepertoireAnzahl, Is.EqualTo(1));
        Assert.That(result.GenreVerteilung, Does.Contain(new Fortissimo.Shared.Statistik.VerteilungsEintrag("Marsch", 1)));
        Assert.That(result.GenreVerteilung, Does.Contain(new Fortissimo.Shared.Statistik.VerteilungsEintrag("Ohne Genre", 1)));
        Assert.That(result.SchwierigkeitsgradVerteilung.Last().Label, Is.EqualTo("Unbekannt"));
    }

    [Test]
    public async Task Notenarchiv_sortiert_Genre_nach_Anzahl_Ohne_Genre_zuletzt()
    {
        var marsch = await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "vortragsarten" && w.Wert == "Marsch");
        var genres = await db.StammdatenWerte.Where(w => w.Kategorie.Key == "notengattungen").OrderBy(w => w.Id).Take(2).ToListAsync();
        var (selten, oft) = (genres[0], genres[1]);
        int?[] ids = [selten.Id, null, oft.Id, null, oft.Id, null];
        db.Musikstuecke.AddRange(ids.Select((genre, i) =>
            new Musikstueck { Titel = $"S{i}", VortragsartId = marsch.Id, GenreId = genre, CreatedAt = DateTime.UtcNow }));
        await db.SaveChangesAsync();

        var result = await service.GetNotenarchivStatistik();

        Assert.That(result.GenreVerteilung.Select(e => e.Label), Is.EqualTo(new[] { oft.Wert, selten.Wert, "Ohne Genre" }));
    }

    // --- getTerminStatistik: Ladelogik (Includes, ZUGESAGT-Filter) ---

    [Test]
    public async Task Termine_laedt_Zusagen_Mindestbesetzung_und_Kunden_korrekt()
    {
        var terminart = await db.Terminarten.SingleAsync(t => t.Wert == "Hochzeit");
        var instrumententyp = new Instrumententyp { Wert = "Kleine Trommel" };
        db.Instrumententypen.Add(instrumententyp);
        var vortragsart = await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "vortragsarten" && w.Wert == "Marsch");
        var mitglied = NeuesMitglied("Anna", "Muster", aktivId);
        var anderesMitglied = NeuesMitglied("Bert", "Beispiel", aktivId);
        var kunde = new Kunde { Name = "Kunde X", CreatedAt = DateTime.UtcNow };
        db.Kunden.Add(kunde);
        await db.SaveChangesAsync();

        db.Instrumentenzuordnungen.Add(new Instrumentenzuordnung { MitgliedId = mitglied.Id, InstrumententypId = instrumententyp.Id, VortragsartId = vortragsart.Id, Stimme = 1 });
        var termin = new Termin
        {
            Bezeichnung = "Konzert", Datum = new DateTime(2026, 1, 1), TerminartId = terminart.Id, OeffentlichSichtbar = true,
            PreisCent = 10000, KundeId = kunde.Id, CreatedAt = DateTime.UtcNow, Status = TerminStatus.ABGESCHLOSSEN,
        };
        termin.TerminMindestbesetzung.Add(new TerminMindestbesetzung { InstrumententypId = instrumententyp.Id, Stimme = 1, Anzahl = 1 });
        db.Termine.Add(termin);
        await db.SaveChangesAsync();

        db.TerminZusagen.Add(new TerminZusage { TerminId = termin.Id, MitgliedId = mitglied.Id, Uuid = Guid.NewGuid().ToString(), Status = ZusageStatus.ZUGESAGT });
        // Ein anderes Mitglied hat abgesagt - darf beim Besetzungsgrad nicht mitzaehlen (die
        // Ladelogik filtert die Include auf ZUGESAGT, siehe StatistikService.GetTerminStatistik).
        db.TerminZusagen.Add(new TerminZusage { TerminId = termin.Id, MitgliedId = anderesMitglied.Id, Uuid = Guid.NewGuid().ToString(), Status = ZusageStatus.ABGESAGT });
        await db.SaveChangesAsync();

        var result = await service.GetTerminStatistik();

        Assert.That(result.EinnahmenGesamtCent, Is.EqualTo(10000));
        Assert.That(result.Besetzungsgrad, Has.Count.EqualTo(1));
        Assert.That(result.Besetzungsgrad[0].Zeilen[0].Zugesagt, Is.EqualTo(1));
        Assert.That(result.Kundenentwicklung.AktuellNachStatus.Erstanfrage, Is.EqualTo(1));
    }

    [Test]
    public async Task Termine_gruppiert_Kundenentwicklung_nach_dem_Anlagejahr_in_Europe_Berlin()
    {
        // 2025-12-31T23:30:00Z liegt in Berlin (CET, UTC+1 im Winter) bereits am
        // 2026-01-01T00:30 - ein Jahr, das ueber die rohe UTC-Jahreszahl (2025) falsch
        // gezaehlt wuerde. Kunde.CreatedAt ist ein echter Zeitstempel, anders als
        // Termin.Datum (UTC-Mitternacht eines Kalendertags, siehe die anderen Tests hier).
        var kunde = new Kunde { Name = "Silvester-Kunde", CreatedAt = new DateTime(2025, 12, 31, 23, 30, 0, DateTimeKind.Utc) };
        db.Kunden.Add(kunde);
        await db.SaveChangesAsync();

        var result = await service.GetTerminStatistik();

        Assert.That(result.Kundenentwicklung.NeuanfragenJeJahr, Is.EqualTo(new List<Fortissimo.Shared.Statistik.JahresAnzahlEintrag> { new(2026, 1) }));
    }

    // --- getZuverlaessigkeitStatistik: fuerStatistik-Filter ---

    [Test]
    public async Task Zuverlaessigkeit_beruecksichtigt_nur_statistikfaehige_Terminarten()
    {
        var statistikfaehig = await db.Terminarten.SingleAsync(t => t.Wert == "Hochzeit");
        var interneFeier = new Terminart { Wert = "Interne Feier", FuerStatistik = false };
        db.Terminarten.Add(interneFeier);
        var mitglied = NeuesMitglied("Anna", "Muster", aktivId);
        await db.SaveChangesAsync();

        var terminA = new Termin { Bezeichnung = "A", Datum = new DateTime(2026, 1, 1), TerminartId = statistikfaehig.Id, Status = TerminStatus.DURCHGEFUEHRT, CreatedAt = DateTime.UtcNow };
        var terminB = new Termin { Bezeichnung = "B", Datum = new DateTime(2026, 1, 1), TerminartId = interneFeier.Id, Status = TerminStatus.DURCHGEFUEHRT, CreatedAt = DateTime.UtcNow };
        db.Termine.AddRange(terminA, terminB);
        await db.SaveChangesAsync();

        db.TerminZusagen.Add(new TerminZusage { TerminId = terminA.Id, MitgliedId = mitglied.Id, Uuid = Guid.NewGuid().ToString(), Status = ZusageStatus.ZUGESAGT });
        db.TerminZusagen.Add(new TerminZusage { TerminId = terminB.Id, MitgliedId = mitglied.Id, Uuid = Guid.NewGuid().ToString(), Status = ZusageStatus.ABGESAGT });
        await db.SaveChangesAsync();

        var result = await service.GetZuverlaessigkeitStatistik();

        // Nur die eine Zusage der statistikfaehigen Terminart zaehlt - die interne Feier
        // (Nenner waere sonst 2) bleibt aussen vor.
        Assert.That(result.ZusageQuoteGesamt, Is.EqualTo(new Fortissimo.Shared.Statistik.QuoteEintrag(1, 1, 1)));
    }

    [Test]
    public async Task Jahre_zaehlt_Quoten_nur_fuer_statistikfaehige_Terminarten_ueber_alle_Mitglieder()
    {
        var statistikfaehig = await db.Terminarten.SingleAsync(t => t.Wert == "Hochzeit");
        var intern = new Terminart { Wert = "Interne Feier (Jahre)", FuerStatistik = false };
        db.Terminarten.Add(intern);
        var weg = NeuesMitglied("Alt", "Weg", ausgetretenId, austritt: new DateTime(2025, 1, 1));
        await db.SaveChangesAsync();
        var a = new Termin { Bezeichnung = "A", Datum = new DateTime(2024, 1, 1), TerminartId = statistikfaehig.Id, Status = TerminStatus.ABGESCHLOSSEN, PreisCent = 100, CreatedAt = DateTime.UtcNow };
        var b = new Termin { Bezeichnung = "B", Datum = new DateTime(2024, 2, 1), TerminartId = intern.Id, Status = TerminStatus.ABGESCHLOSSEN, PreisCent = 200, CreatedAt = DateTime.UtcNow };
        db.Termine.AddRange(a, b);
        await db.SaveChangesAsync();
        db.TerminZusagen.AddRange(
            new TerminZusage { TerminId = a.Id, MitgliedId = weg.Id, Uuid = Guid.NewGuid().ToString(), Status = ZusageStatus.ZUGESAGT },
            new TerminZusage { TerminId = b.Id, MitgliedId = weg.Id, Uuid = Guid.NewGuid().ToString(), Status = ZusageStatus.ABGESAGT });
        await db.SaveChangesAsync();

        var jahr = (await service.GetJahresUeberblick()).Single(j => j.Jahr == 2024);

        Assert.That(jahr.Termine, Is.EqualTo(2));
        Assert.That(jahr.EinnahmenCent, Is.EqualTo(300));
        Assert.That(jahr.Zusagequote, Is.EqualTo(new QuoteEintrag(1, 1, 1)));
    }

    private async Task<(int Anna, int Bert, int Passiv)> DetailBestand()
    {
        var art = await db.Terminarten.SingleAsync(t => t.Wert == "Hochzeit");
        var anna = NeuesMitglied("Anna", "A", aktivId);
        var bert = NeuesMitglied("Bert", "B", aktivId);
        var passiv = NeuesMitglied("Paul", "P", passivId, nimmtTeil: false);
        await db.SaveChangesAsync();
        Termin Neu(string name, int monat, TerminStatus status) =>
            new() { Bezeichnung = name, Datum = new DateTime(2025, monat, 1), TerminartId = art.Id, Status = status, CreatedAt = DateTime.UtcNow };
        var erster = Neu("Erster", 1, TerminStatus.DURCHGEFUEHRT);
        var zweiter = Neu("Zweiter", 2, TerminStatus.ABGESCHLOSSEN);
        var spaeter = Neu("Noch offen", 3, TerminStatus.BESTAETIGT);
        db.Termine.AddRange(erster, zweiter, spaeter);
        await db.SaveChangesAsync();
        TerminZusage Satz(Termin t, Mitglied m, ZusageStatus s) =>
            new() { TerminId = t.Id, MitgliedId = m.Id, Uuid = Guid.NewGuid().ToString(), Status = s };
        db.TerminZusagen.AddRange(
            Satz(erster, anna, ZusageStatus.ZUGESAGT), Satz(zweiter, anna, ZusageStatus.ZUGESAGT), Satz(spaeter, anna, ZusageStatus.OFFEN),
            Satz(erster, bert, ZusageStatus.ZUGESAGT), Satz(zweiter, bert, ZusageStatus.ABGESAGT),
            Satz(erster, passiv, ZusageStatus.ZUGESAGT));
        db.TerminAnwesenheiten.AddRange(
            new TerminAnwesenheit { TerminId = erster.Id, MitgliedId = anna.Id },
            new TerminAnwesenheit { TerminId = erster.Id, MitgliedId = bert.Id });
        await db.SaveChangesAsync();
        return (anna.Id, bert.Id, passiv.Id);
    }

    [Test]
    public async Task Detail_Zusagen_liefert_alle_durchgefuehrten_Saetze_neueste_zuerst()
    {
        var (anna, bert, _) = await DetailBestand();

        var detail = await service.GetZusagenDetail(bert, ZusagenDetailArt.Zusagen);

        Assert.That((detail.Name, detail.Zaehler, detail.Nenner), Is.EqualTo(("Bert B", 1, 2)));
        Assert.That(detail.Zeilen.Select(z => z.Bezeichnung), Is.EqualTo(new[] { "Zweiter", "Erster" }));
        // Anna steht mit 2 von 2 vor Bert.
        Assert.That((detail.VorherigesMitgliedId, detail.NaechstesMitgliedId), Is.EqualTo(((int?)anna, (int?)null)));
    }

    [Test]
    public async Task Detail_Fehlt_liefert_nur_zugesagte_und_markiert_Fehltage()
    {
        var (anna, _, _) = await DetailBestand();

        var detail = await service.GetZusagenDetail(anna, ZusagenDetailArt.Fehlt);

        Assert.That((detail.Zaehler, detail.Nenner), Is.EqualTo((1, 2)));
        Assert.That(detail.Zeilen.Select(z => z.Anwesend), Is.EqualTo(new[] { false, true }));
        // Bert hat nie gefehlt und kommt beim Blaettern nicht vor.
        Assert.That((detail.VorherigesMitgliedId, detail.NaechstesMitgliedId), Is.EqualTo(((int?)null, (int?)null)));
    }

    [Test]
    public async Task Detail_ausserhalb_der_Liste_hat_keine_Nachbarn()
    {
        var (_, _, passiv) = await DetailBestand();

        var detail = await service.GetZusagenDetail(passiv, ZusagenDetailArt.Zusagen);

        Assert.That(detail.Zeilen, Has.Count.EqualTo(1));
        Assert.That((detail.VorherigesMitgliedId, detail.NaechstesMitgliedId), Is.EqualTo(((int?)null, (int?)null)));
    }

    [Test]
    public void Detail_unbekanntes_Mitglied_ist_404()
    {
        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.GetZusagenDetail(999999, ZusagenDetailArt.Zusagen));

        Assert.That(fehler!.StatusCode, Is.EqualTo(404));
    }

    // --- getProbenplanungStatistik: Ladelogik ---

    [Test]
    public async Task Probenplanung_laedt_Einzelproben_und_Anwesenheiten()
    {
        var mitglied = NeuesMitglied("Anna", "Muster", aktivId);
        mitglied.MitgliedProbenreihe.Add(new MitgliedProbenreihe { ProbenreiheId = probenreiheId });
        await db.SaveChangesAsync();

        var einzelprobe = new Einzelprobe { ProbenreiheId = probenreiheId, Datum = new DateTime(2026, 1, 1), Status = EinzelprobeStatus.STATTFINDEND, CreatedAt = DateTime.UtcNow };
        db.Einzelproben.Add(einzelprobe);
        await db.SaveChangesAsync();
        db.ProbenAnwesenheiten.Add(new ProbenAnwesenheit { EinzelprobeId = einzelprobe.Id, MitgliedId = mitglied.Id });
        await db.SaveChangesAsync();

        var result = await service.GetProbenplanungStatistik();

        Assert.That(result.JeProbenreihe.Single(p => p.ProbenreiheId == probenreiheId).Stattfindend, Is.EqualTo(1));
        Assert.That(result.AnwesenheitsquoteJeMitglied, Is.EqualTo(new List<Fortissimo.Shared.Statistik.MitgliedProbenQuoteEintrag>
        {
            new(mitglied.Id, "Anna Muster", probenreiheId, "Hauptprobe", 1, 1, 1),
        }));
    }

    // --- getMitgliedZusageStatistik: Filter auf mitgliedId + Status + fuerStatistik ---

    [Test]
    public async Task MitgliedZusageStatistik_filtert_auf_das_angegebene_Mitglied()
    {
        var terminart = await db.Terminarten.SingleAsync(t => t.Wert == "Hochzeit");
        var mitgliedA = NeuesMitglied("Anna", "Muster", aktivId);
        var mitgliedB = NeuesMitglied("Bert", "Beispiel", aktivId);
        await db.SaveChangesAsync();

        var termin = new Termin { Bezeichnung = "Konzert", Datum = new DateTime(2026, 1, 1), TerminartId = terminart.Id, Status = TerminStatus.DURCHGEFUEHRT, CreatedAt = DateTime.UtcNow };
        db.Termine.Add(termin);
        await db.SaveChangesAsync();

        db.TerminZusagen.Add(new TerminZusage { TerminId = termin.Id, MitgliedId = mitgliedA.Id, Uuid = Guid.NewGuid().ToString(), Status = ZusageStatus.ZUGESAGT });
        db.TerminZusagen.Add(new TerminZusage { TerminId = termin.Id, MitgliedId = mitgliedB.Id, Uuid = Guid.NewGuid().ToString(), Status = ZusageStatus.ABGESAGT });
        await db.SaveChangesAsync();

        var result = await service.GetMitgliedZusageStatistik(mitgliedA.Id);

        Assert.That(result.Moeglich, Is.EqualTo(1));
        Assert.That(result.Zugesagt, Is.EqualTo(1));
    }

    [Test]
    public async Task MitgliedZusageStatistik_zaehlt_nur_statistikfaehige_und_nicht_stornierte_Termine()
    {
        // Ohne diesen Test wuerde nichts verhindern, dass interne (nicht statistikfaehige)
        // oder stornierte Termine in die Zuverlaessigkeitszahlen eines Mitglieds einfliessen -
        // die reine Funktion (StatistikMitgliedTests) bekommt ihre Eingabe bereits gefiltert
        // und kann das selbst nicht pruefen; das ist Sache dieses Loaders (siehe
        // statistik-mitglied.spec.ts: "fragt durchgefuehrte und bestaetigte Termine
        // statistikfaehiger Terminarten ab").
        var statistikfaehig = await db.Terminarten.SingleAsync(t => t.Wert == "Hochzeit");
        var interneFeier = new Terminart { Wert = "Interne Feier (Mitglied)", FuerStatistik = false };
        db.Terminarten.Add(interneFeier);
        var mitglied = NeuesMitglied("Anna", "Muster", aktivId);
        await db.SaveChangesAsync();

        var zaehltMit = new Termin { Bezeichnung = "Zaehlt", Datum = new DateTime(2026, 1, 1), TerminartId = statistikfaehig.Id, Status = TerminStatus.DURCHGEFUEHRT, CreatedAt = DateTime.UtcNow };
        var nichtStatistikfaehig = new Termin { Bezeichnung = "Interne Feier", Datum = new DateTime(2026, 2, 1), TerminartId = interneFeier.Id, Status = TerminStatus.DURCHGEFUEHRT, CreatedAt = DateTime.UtcNow };
        var storniert = new Termin { Bezeichnung = "Storniert", Datum = new DateTime(2026, 3, 1), TerminartId = statistikfaehig.Id, Status = TerminStatus.STORNIERT, CreatedAt = DateTime.UtcNow };
        db.Termine.AddRange(zaehltMit, nichtStatistikfaehig, storniert);
        await db.SaveChangesAsync();

        db.TerminZusagen.Add(new TerminZusage { TerminId = zaehltMit.Id, MitgliedId = mitglied.Id, Uuid = Guid.NewGuid().ToString(), Status = ZusageStatus.ZUGESAGT });
        db.TerminZusagen.Add(new TerminZusage { TerminId = nichtStatistikfaehig.Id, MitgliedId = mitglied.Id, Uuid = Guid.NewGuid().ToString(), Status = ZusageStatus.ZUGESAGT });
        db.TerminZusagen.Add(new TerminZusage { TerminId = storniert.Id, MitgliedId = mitglied.Id, Uuid = Guid.NewGuid().ToString(), Status = ZusageStatus.ZUGESAGT });
        await db.SaveChangesAsync();

        var result = await service.GetMitgliedZusageStatistik(mitglied.Id);

        // Nur der statistikfaehige, durchgefuehrte Termin zaehlt - weder die interne Feier
        // noch der stornierte Termin duerfen die Grundgesamtheit vergroessern.
        Assert.That(result.Moeglich, Is.EqualTo(1));
        Assert.That(result.Zugesagt, Is.EqualTo(1));
    }

    // --- getKundeAuftrittsStatistik: Filter auf kundeId + Sortierung ---

    [Test]
    public async Task KundeAuftrittsStatistik_filtert_auf_den_angegebenen_Kunden_und_sortiert_nach_Datum()
    {
        var terminart = await db.Terminarten.SingleAsync(t => t.Wert == "Hochzeit");
        var kundeA = new Kunde { Name = "Kunde A", CreatedAt = DateTime.UtcNow };
        var kundeB = new Kunde { Name = "Kunde B", CreatedAt = DateTime.UtcNow };
        db.Kunden.AddRange(kundeA, kundeB);
        await db.SaveChangesAsync();

        db.Termine.AddRange(
            new Termin { Bezeichnung = "Spaeter", Datum = new DateTime(2026, 6, 1), TerminartId = terminart.Id, Status = TerminStatus.ABGESCHLOSSEN, PreisCent = 10000, KundeId = kundeA.Id, CreatedAt = DateTime.UtcNow },
            new Termin { Bezeichnung = "Frueher", Datum = new DateTime(2025, 1, 1), TerminartId = terminart.Id, Status = TerminStatus.ABGESCHLOSSEN, PreisCent = 5000, KundeId = kundeA.Id, CreatedAt = DateTime.UtcNow },
            new Termin { Bezeichnung = "Anderer Kunde", Datum = new DateTime(2025, 6, 1), TerminartId = terminart.Id, Status = TerminStatus.DURCHGEFUEHRT, PreisCent = 20000, KundeId = kundeB.Id, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var result = await service.GetKundeAuftrittsStatistik(kundeA.Id);

        Assert.That(result.AnzahlTermine, Is.EqualTo(2));
        Assert.That(result.UmsatzGesamtCent, Is.EqualTo(15000));
        // "Frueher" (2025) muss trotz spaeterer DB-Einfuegereihenfolge als erster Termin gelten.
        Assert.That(result.ErsterTermin, Is.EqualTo("2025-01-01T00:00:00.000Z"));
    }
}
