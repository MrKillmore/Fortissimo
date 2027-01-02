using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Demodaten;

/// Der zweite Teil: alles, was ein Datum hat. Termine mit ihren Zusagen, Proben mit ihrer
/// Anwesenheit, Rechnungen und Spielauftraege.
///
/// Der Zeitraum haengt an **heute**, nicht an festen Jahreszahlen: zwei Jahre zurueck,
/// neun Monate nach vorn. Eine Demo, deren juengster Termin zwei Jahre alt ist, wirkt
/// verwaist - und die Terminliste oeffnet im laufenden Jahr.
public sealed partial class Demobestand
{
    private readonly List<Termin> termine = [];

    private async Task LegeKundenAn(CancellationToken abbruch)
    {
        foreach (var (name, ansprechpartner) in Erfundeneswelt.Kunden)
        {
            var privat = name.StartsWith("Familie", StringComparison.Ordinal);
            var kunde = new Kunde
            {
                Name = name,
                Ansprechpartner = ansprechpartner,
                Status = privat ? KundeStatus.ERSTANFRAGE : KundeStatus.KUNDE,
                Strasse = $"{Erfundeneswelt.Strassen[zufall.Next(Erfundeneswelt.Strassen.Length)]} {zufall.Next(1, 40)}",
                Plz = Erfundeneswelt.Plz,
                Ort = Erfundeneswelt.Ort,
                Telefon = $"01234 {zufall.Next(100000, 999999)}",
                Email = $"kontakt@{Kleinbuchstaben(name.Split(' ')[0])}.example",
                StandardDauerAuftrittMinuten = privat ? null : 45,
            };
            db.Kunden.Add(kunde);
            kunden.Add(kunde);
        }
        await db.SaveChangesAsync(abbruch);
    }

    /// Terminarten samt Vortragsart und Mindestbesetzung.
    ///
    /// Die **Mindestbesetzung** ist der Grund, warum die Besetzungsübersicht am Termin
    /// ueberhaupt rechnen kann: Sie sagt, wie viele je Instrument und Stimme gebraucht
    /// werden. Ohne sie bliebe der Block auf jeder Demo-Terminseite grau.
    private async Task LegeTerminartenAn(CancellationToken abbruch)
    {
        foreach (var (name, preis, mitVortragsart) in Erfundeneswelt.Terminarten)
        {
            var art = new Terminart
            {
                Wert = name,
                Sortierung = terminarten.Count,
                Aktiv = true,
                PreisvorschlagCent = preis,
                // Interne Anlaesse haben keine Vortragsart - bei einer
                // Jahreshauptversammlung spielt niemand, und die Besetzung waere Unsinn.
                VortragsartId = mitVortragsart
                    ? Wert("vortragsarten", name is "Wertungsspiel" ? "Konzert" : "Marsch")
                    : null,
            };
            db.Terminarten.Add(art);
            terminarten.Add(art);
        }
        await db.SaveChangesAsync(abbruch);

        var marschbesetzung = new (string Instrument, int Stimme, int Anzahl)[]
        {
            ("Böhmflöte", 1, 6), ("Böhmflöte", 2, 4), ("Böhmflöte", 3, 2),
            ("Marschtrommel", 1, 4), ("Marschtrommel", 2, 2),
            ("Große Trommel", 1, 1), ("Becken", 1, 1), ("Naturfanfare", 1, 3), ("Lyra", 1, 1),
        };

        foreach (var art in terminarten.Where(a => a.VortragsartId is not null))
            foreach (var (instrument, stimme, anzahl) in marschbesetzung)
                db.TerminartMindestbesetzungen.Add(new TerminartMindestbesetzung
                {
                    TerminartId = art.Id,
                    InstrumententypId = instrumententypen.Single(t => t.Wert == instrument).Id,
                    Stimme = stimme,
                    // Ein Wertungsspiel verlangt mehr als ein Laternenumzug.
                    Anzahl = art.Wert is "Wertungsspiel" ? anzahl + 1 : anzahl,
                });

        await db.SaveChangesAsync(abbruch);
    }

    private async Task LegeMusikstueckeAn(CancellationToken abbruch)
    {
        foreach (var (titel, komponist, gattung, konzert, grad) in Erfundeneswelt.Musikstuecke)
            db.Musikstuecke.Add(new Musikstueck
            {
                Titel = titel,
                Komponist = komponist,
                Verlag = "Musterverlag Aue",
                GenreId = Wert("notengattungen", gattung),
                VortragsartId = Wert("vortragsarten", konzert ? "Konzert" : "Marsch"),
                Schwierigkeitsgrad = grad,
                // Zwei Drittel gehoeren zum aktuellen Repertoire - der Rest liegt im
                // Archiv und taucht nur in der Gesamtliste auf.
                Repertoire = zufall.Next(3) > 0,
                DauerMinuten = konzert ? zufall.Next(4, 9) : zufall.Next(2, 5),
            });

        await db.SaveChangesAsync(abbruch);
    }

    /// Ausruestung, teils ausgegeben. Der ausgegebene Teil ist wichtig: Ohne ihn zeigt der
    /// Reiter "Mitwirkung" am Mitglied nichts, und die Ausruestungsliste haette nur den
    /// Zustand "Im Lager".
    private async Task LegeAusruestungAn(CancellationToken abbruch)
    {
        var aktive = mitglieder.Where(m => m.RegisterId is not null).ToList();
        var nummer = 1;

        foreach (var (typ, auspraegung) in Erfundeneswelt.Ausruestung)
            // Drei Stueck je Art - damit es etwas zu verteilen gibt.
            foreach (var _ in Enumerable.Range(0, 3))
            {
                var ausgegeben = zufall.Next(3) == 0 && aktive.Count > 0;
                var empfaenger = ausgegeben ? aktive[zufall.Next(aktive.Count)] : null;

                db.Ausruestungsgegenstaende.Add(new Ausruestungsgegenstand
                {
                    AusruestungstypId = Wert("ausruestungstypen", typ),
                    InstrumententypId = typ == "Instrument"
                        ? instrumententypen[zufall.Next(instrumententypen.Count)].Id
                        : null,
                    Auspraegung = auspraegung,
                    Inventarnummer = $"INV-{nummer++:000}",
                    Anschaffungsdatum = DateTime.SpecifyKind(Heute.AddDays(-zufall.Next(200, 3000)), DateTimeKind.Utc),
                    AnschaffungspreisCent = zufall.Next(4, 60) * 2500,
                    AusgegebenAnMitgliedId = empfaenger?.Id,
                    // Ausgabedatum und Empfaenger gehoeren zusammen - eines ohne das
                    // andere ergibt "Im Lager" in der Liste und "ausgegeben am" im Druck.
                    Ausgabedatum = ausgegeben
                        ? DateTime.SpecifyKind(Heute.AddDays(-zufall.Next(10, 800)), DateTimeKind.Utc)
                        : null,
                });
            }

        await db.SaveChangesAsync(abbruch);
    }

    // --- Termine ---------------------------------------------------------------

    /// Rund hundertzwanzig Termine ueber knapp drei Jahre, mit Zusagen und Anwesenheit.
    ///
    /// Vergangene und kuenftige Termine verhalten sich verschieden, und das ist der Kern:
    /// Bei einem vergangenen Termin ist fast alles beantwortet und es gibt Anwesenheit,
    /// bei einem kuenftigen stehen Zusagen offen. Waeren alle gleich, zeigte weder die
    /// Erinnerungsautomatik noch die Anwesenheitsstatistik etwas Sinnvolles.
    private async Task LegeTermineAn(CancellationToken abbruch)
    {
        var von = Heute.AddYears(-2);
        var bis = Heute.AddMonths(9);

        // Jeder Anlass hoechstens einmal je Jahr. Ohne diese Regel stand in der
        // Terminliste zweimal im Januar "Jahreshauptversammlung 2026" - das sieht nicht
        // nach einem Vereinsjahr aus, sondern nach einem Fehler.
        var vergeben = new HashSet<string>();

        for (var tag = von; tag <= bis; tag = tag.AddDays(zufall.Next(4, 12)))
        {
            var art = terminarten[zufall.Next(terminarten.Count)];
            var anlaesse = Erfundeneswelt.Anlaesse.Single(a => a.Terminart == art.Wert).Anlaesse;

            // Von einer zufaelligen Stelle aus reihum suchen, was in diesem Jahr noch frei
            // ist. Ist alles vergeben, faellt der Termin aus - besser ein Jahr mit vierzig
            // Terminen als eines mit zwei gleichnamigen.
            var start = zufall.Next(anlaesse.Length);
            string? bezeichnung = null;
            for (var i = 0; i < anlaesse.Length; i++)
            {
                var kandidat = $"{anlaesse[(start + i) % anlaesse.Length]} {tag:yyyy}";
                if (vergeben.Add(kandidat)) { bezeichnung = kandidat; break; }
            }
            if (bezeichnung is null) continue;

            var vergangen = tag < Heute;
            var bezahlt = art.PreisvorschlagCent is not null;

            var termin = new Termin
            {
                Bezeichnung = bezeichnung,
                Datum = DateTime.SpecifyKind(tag, DateTimeKind.Utc),
                TerminartId = art.Id,
                KundeId = bezahlt ? kunden[zufall.Next(kunden.Count)].Id : null,
                PreisCent = art.PreisvorschlagCent,
                Auftrittsort = bezahlt ? $"{Erfundeneswelt.Strassen[zufall.Next(Erfundeneswelt.Strassen.Length)]}, {Erfundeneswelt.Ort}" : null,
                Treffpunkt = "Vereinsheim Am Deich 12",
                Status = vergangen
                    ? (zufall.Next(12) == 0 ? TerminStatus.STORNIERT : TerminStatus.DURCHGEFUEHRT)
                    : (zufall.Next(3) == 0 ? TerminStatus.ANGEFRAGT : TerminStatus.BESTAETIGT),
                OeffentlichSichtbar = bezahlt,
                DauerGesamtMinuten = bezahlt ? zufall.Next(2, 5) * 30 : null,
                DauerAuftrittMinuten = bezahlt ? 45 : null,
            };
            db.Termine.Add(termin);
            termine.Add(termin);
        }

        await db.SaveChangesAsync(abbruch);
        await UebernimmMindestbesetzungAnDieTermine(abbruch);
        await LegeZusagenAn(abbruch);
    }

    /// Die Mindestbesetzung der Terminart auf die Termine kopieren.
    ///
    /// Sie ist an der Terminart nur eine **Vorlage**; gerechnet wird mit der am Termin
    /// (`TermineService.GetBesetzung` liest `termin.TerminMindestbesetzung`). Die Anwendung
    /// kopiert sie beim Anlegen eines Termins - dieser Erzeuger schreibt die Termine direkt
    /// in die Datenbank und muss es deshalb selbst tun.
    ///
    /// Ohne diesen Schritt blieb die Spalte "Min." in der Besetzungsübersicht der Demo
    /// leer und die Unterbesetzung wurde nie rot - beim ersten Lauf genau so gesehen.
    private async Task UebernimmMindestbesetzungAnDieTermine(CancellationToken abbruch)
    {
        var vorlagen = await db.TerminartMindestbesetzungen.AsNoTracking().ToListAsync(abbruch);

        foreach (var termin in termine)
            foreach (var v in vorlagen.Where(v => v.TerminartId == termin.TerminartId))
                db.TerminMindestbesetzungen.Add(new TerminMindestbesetzung
                {
                    TerminId = termin.Id,
                    InstrumententypId = v.InstrumententypId,
                    Stimme = v.Stimme,
                    Anzahl = v.Anzahl,
                });

        await db.SaveChangesAsync(abbruch);
    }

    private async Task LegeZusagenAn(CancellationToken abbruch)
    {
        // Eingeladen wird, wer an Spielterminen teilnimmt - genau wie in der Anwendung.
        var eingeladene = mitglieder.Where(m => m.NimmtAnSpielterminenTeil).ToList();

        foreach (var termin in termine)
        {
            var vergangen = termin.Datum < Heute;
            if (termin.Status == TerminStatus.STORNIERT && !vergangen) continue;

            foreach (var m in eingeladene)
            {
                // Nicht jeder wird zu jedem Termin angefragt: Bei internen Anlaessen ist
                // der Kreis kleiner.
                if (termin.PreisCent is null && zufall.Next(3) == 0) continue;

                var status = vergangen
                    ? (zufall.Next(10) switch { < 7 => ZusageStatus.ZUGESAGT, < 9 => ZusageStatus.ABGESAGT, _ => ZusageStatus.OFFEN })
                    : (zufall.Next(10) switch { < 5 => ZusageStatus.ZUGESAGT, < 7 => ZusageStatus.ABGESAGT, _ => ZusageStatus.OFFEN });

                db.TerminZusagen.Add(new TerminZusage
                {
                    TerminId = termin.Id,
                    MitgliedId = m.Id,
                    Status = status,
                    // Die Uuid traegt den oeffentlichen Antwortlink - ohne sie liesse sich
                    // die Zusageseite in der Demo nicht vorfuehren.
                    Uuid = Guid.NewGuid().ToString(),
                });

                // Anwesend war, wer zugesagt hatte - abzueglich der ueblichen Ausfaelle.
                if (vergangen && status == ZusageStatus.ZUGESAGT && zufall.Next(10) > 0)
                    db.TerminAnwesenheiten.Add(new TerminAnwesenheit { TerminId = termin.Id, MitgliedId = m.Id });
            }

            await db.SaveChangesAsync(abbruch);
        }
    }

    /// Proben der letzten sechs Monate, wöchentlich, mit Anwesenheit.
    private async Task LegeEinzelprobenAn(CancellationToken abbruch)
    {
        foreach (var reihe in probenreihen)
        {
            var teilnehmer = await db.MitgliedProbenreihen
                .Where(z => z.ProbenreiheId == reihe.Id).Select(z => z.MitgliedId).ToListAsync(abbruch);

            for (var tag = Heute.AddMonths(-6); tag <= Heute.AddMonths(1); tag = tag.AddDays(7))
            {
                var probe = new Einzelprobe
                {
                    ProbenreiheId = reihe.Id,
                    Datum = DateTime.SpecifyKind(tag, DateTimeKind.Utc),
                    // Ab und zu faellt eine Probe aus - sonst zeigt der Status nie etwas.
                    Status = zufall.Next(12) == 0 ? EinzelprobeStatus.AUSGEFALLEN : EinzelprobeStatus.STATTFINDEND,
                };
                db.Einzelproben.Add(probe);
                await db.SaveChangesAsync(abbruch);

                if (tag >= Heute || probe.Status == EinzelprobeStatus.AUSGEFALLEN) continue;

                foreach (var mitgliedId in teilnehmer.Where(_ => zufall.Next(10) > 1))
                    db.ProbenAnwesenheiten.Add(new ProbenAnwesenheit { EinzelprobeId = probe.Id, MitgliedId = mitgliedId });

                await db.SaveChangesAsync(abbruch);
            }
        }
    }

    /// Bildet ab, wie ein Verein aussieht, der den Terminstatus "abgeschlossen" benutzt.
    ///
    /// Aeltere durchgefuehrte Termine sind abgeschlossen, juengere schliessen sich nach derselben
    /// Regel wie in der Anwendung selbst ab (durchgefuehrt, Anwesenheit gepflegt, Rechnung - bei
    /// Preis - bezahlt oder storniert). Was dann uebrig bleibt, sind die alltaeglichen Nachzuegler:
    /// ein offener Rechnungsstand, ein vergessener Status, eine nicht abgehakte Anwesenheit. Ohne
    /// sie zeigte die Pruefansicht in der Vorfuehrung eine leere Liste oder - wie vor dieser
    /// Regel - fast jeden Termin der letzten zwei Jahre.
    private async Task SchliesseAlteTermineAb(CancellationToken abbruch)
    {
        var schwelle = Heute.AddDays(-75);

        // Unter den juengeren bezahlten Auftritten: einer mit gestellter, noch offener Rechnung
        // und einer mit bezahlter - der zweite schliesst sich unten von selbst ab.
        var jungeBezahlte = termine
            .Where(t => t.Status == TerminStatus.DURCHGEFUEHRT && t.PreisCent is > 0 && t.Datum < Heute && t.Datum >= schwelle)
            .OrderBy(t => t.Datum)
            .ToList();
        var nummer = 900;
        foreach (var (termin, status) in jungeBezahlte.Take(2).Zip([RechnungStatus.OFFEN, RechnungStatus.BEZAHLT]))
        {
            var brutto = termin.PreisCent!.Value;
            db.Rechnungen.Add(new Rechnung
            {
                TerminId = termin.Id,
                Rechnungsnummer = $"{termin.Id}{nummer++}",
                BruttoCent = brutto,
                SteuersatzProzent = 7,
                SteuerbetragCent = (int)Math.Round(brutto * 7 / 107.0, MidpointRounding.AwayFromZero),
                Status = status,
                Zahlungsart = Zahlungsart.UEBERWEISUNG,
                VersendetAm = DateTime.SpecifyKind(termin.Datum.AddDays(7), DateTimeKind.Utc),
                VersendetAn = "kontakt@kunde.example",
            });
        }
        await db.SaveChangesAsync(abbruch);

        var mitAnwesenheit = (await db.TerminAnwesenheiten.Select(a => a.TerminId).Distinct().ToListAsync(abbruch)).ToHashSet();
        var rechnungen = await db.Rechnungen.ToDictionaryAsync(r => r.TerminId, r => r.Status, abbruch);

        foreach (var termin in termine.Where(t => t.Status == TerminStatus.DURCHGEFUEHRT && t.Datum < Heute))
        {
            var hatRechnung = rechnungen.TryGetValue(termin.Id, out var rechnung);
            var rechnungInOrdnung = (termin.PreisCent ?? 0) > 0
                ? hatRechnung && rechnung != RechnungStatus.OFFEN
                : !hatRechnung || rechnung != RechnungStatus.OFFEN;
            if (termin.Datum < schwelle || (mitAnwesenheit.Contains(termin.Id) && rechnungInOrdnung))
                termin.Status = TerminStatus.ABGESCHLOSSEN;
        }

        // Unter den juengsten abgeschlossenen Terminen: zwei mit vergessenem Status und einer, bei dem
        // niemand die Anwesenheit abgehakt hat.
        var juengste = termine
            .Where(t => t.Datum < Heute && t.Datum >= schwelle && t.Status == TerminStatus.ABGESCHLOSSEN)
            .OrderByDescending(t => t.Datum)
            .ToList();
        var ohneAnwesenheit = juengste.FirstOrDefault();
        foreach (var vergessen in juengste.Skip(1).Take(2))
            vergessen.Status = TerminStatus.BESTAETIGT;
        if (ohneAnwesenheit is not null)
        {
            ohneAnwesenheit.Status = TerminStatus.DURCHGEFUEHRT;
            db.TerminAnwesenheiten.RemoveRange(await db.TerminAnwesenheiten.Where(a => a.TerminId == ohneAnwesenheit.Id).ToListAsync(abbruch));
        }

        await db.SaveChangesAsync(abbruch);
    }

    /// Spielauftraege und Rechnungen fuer einen Teil der bezahlten Termine - **ohne PDF**.
    ///
    /// Die Dokumente entstehen sonst beim Erzeugen aus der Anwendung heraus und landen im
    /// Objektspeicher; ein Generator, der Dateien in die Ablage schreibt, braeuchte deren
    /// Zugangsdaten und haette einen zweiten Weg dorthin. In der Demo lassen sich die
    /// Dokumente an jedem Termin mit einem Klick erzeugen - das IST der vorzufuehrende Weg.
    private async Task LegeAbrechnungAn(CancellationToken abbruch)
    {
        var abzurechnen = termine
            .Where(t => t.PreisCent is not null && t.Status == TerminStatus.DURCHGEFUEHRT)
            .OrderBy(t => t.Datum)
            .Take(14)
            .ToList();

        var steuersatz = 7;
        var nummer = 1;

        foreach (var termin in abzurechnen)
        {
            db.Spielauftraege.Add(new Spielauftrag
            {
                TerminId = termin.Id,
                Status = SpielauftragStatus.UNTERSCHRIEBEN,
                VersendetAm = DateTime.SpecifyKind(termin.Datum.AddDays(-21), DateTimeKind.Utc),
                VersendetAn = "kontakt@kunde.example",
            });

            // Nur fuer einen Teil gibt es schon eine Rechnung - sonst steht auf keinem
            // Termin mehr "Rechnung fehlt", und der Abrechnungsreiter zeigt nur einen Fall.
            if (nummer % 3 == 0) { nummer++; continue; }

            var brutto = termin.PreisCent!.Value;
            var steuer = (int)Math.Round(brutto * steuersatz / (100.0 + steuersatz), MidpointRounding.AwayFromZero);

            db.Rechnungen.Add(new Rechnung
            {
                TerminId = termin.Id,
                Rechnungsnummer = $"{termin.Id}{nummer:000}",
                BruttoCent = brutto,
                SteuersatzProzent = steuersatz,
                SteuerbetragCent = steuer,
                Status = nummer % 4 == 0 ? RechnungStatus.OFFEN : RechnungStatus.BEZAHLT,
                Zahlungsart = Zahlungsart.UEBERWEISUNG,
                VersendetAm = DateTime.SpecifyKind(termin.Datum.AddDays(7), DateTimeKind.Utc),
                VersendetAn = "kontakt@kunde.example",
            });
            nummer++;
        }

        await db.SaveChangesAsync(abbruch);
    }
}
