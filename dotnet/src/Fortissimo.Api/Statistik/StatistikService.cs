using Fortissimo.Api.Common;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Statistik;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Statistik;

/// <summary>
/// Acht Auswertungen, ohne eigenes Repository direkt gegen den DbContext. Fuenf davon
/// delegieren an eine reine Berechnungsfunktion in einer eigenen Datei (StatistikTermine,
/// -Zuverlaessigkeit, -Probenplanung, -Mitglied, -Kunde) - diese Klasse laedt nur und
/// bildet auf deren Eingabeform ab.
/// </summary>
public sealed class StatistikService(FortissimoDbContext db)
{
    /// <summary>The label of pieces without a genre; it is always listed last.</summary>
    private const string OhneGenre = "Ohne Genre";

    private static readonly string[] AltersgruppenReihenfolge = ["unter 18", "18–30", "31–45", "46–60", "über 60", "Unbekannt"];

    public async Task<MitgliederStatistikDto> GetMitgliederStatistik()
    {
        var alleMitglieder = await db.Mitglieder.AsNoTracking()
            .Include(m => m.Geschlecht)
            .Include(m => m.Mitgliedsstatus)
            .Include(m => m.Register)
            .Include(m => m.Jackengroesse)
            .Include(m => m.Hosengroesse)
            .Include(m => m.Instrumentenzuordnung).ThenInclude(z => z.Instrumententyp)
            .Include(m => m.Instrumentenzuordnung).ThenInclude(z => z.Vortragsart)
            .ToListAsync();

        // Die Vortragsarten kommen aus den Stammdaten, nicht aus den vorhandenen
        // Zuordnungen: Eine Vortragsart, in der NIEMAND ein Instrument hinterlegt hat,
        // ist eine Aussage - sie einfach wegzulassen verschwiege sie.
        var vortragsarten = await db.StammdatenWerte.AsNoTracking()
            .Where(w => w.Kategorie.Key == Vortragsartenkategorie && w.Aktiv)
            .OrderBy(w => w.Sortierung).ThenBy(w => w.Wert)
            .Select(w => w.Wert)
            .ToListAsync();

        // Die reinen Verteilungen (Bestand, Register, Alter, Groessen) zeigen, wer gerade
        // aktiv mitspielt: kein Austritt, kein blosser Kontakt und "nimmt an Spielterminen
        // teil". Passive Mitglieder und Ausgetretene bleiben aussen vor - sie gehoeren nicht
        // in eine Momentaufnahme des aktiven Vereins.
        //
        // Die historische Entwicklung weiter unten (MitgliederEntwicklung, Ein- und
        // Austritte je Jahr) rechnet BEWUSST mit alleMitglieder: Wer 1995 dabei war, gehoert
        // in die Kurve von 1995, egal ob er heute passiv oder ausgetreten ist.
        var aktiveMitglieder = alleMitglieder
            .Where(m => m.Austrittsdatum is null && m.Mitgliedsstatus.Wert != "Kontakt/kein Mitglied" && m.NimmtAnSpielterminenTeil)
            .ToList();

        var instrumenteJeVortragsart = InstrumenteJeVortragsartBerechnen(aktiveMitglieder, vortragsarten);

        // "heute" ausdruecklich in Europe/Berlin, nicht ueber DateTime.UtcNow - Alter und
        // Zugehoerigkeitsdauer sollen dem Kalendertag folgen, den die Verwaltung selbst sieht.
        var heute = Zeitzone.NachBerlin(DateTime.UtcNow);

        var zugehoerigkeitsjahre = new List<double>();
        foreach (var mitglied in aktiveMitglieder)
        {
            if (mitglied.Eintrittsdatum is null) continue;
            var ende = mitglied.Austrittsdatum ?? heute;
            zugehoerigkeitsjahre.Add((ende - mitglied.Eintrittsdatum.Value).TotalDays / 365.25);
        }
        double? durchschnittlicheZugehoerigkeitsjahre = zugehoerigkeitsjahre.Count > 0
            ? Math.Round(zugehoerigkeitsjahre.Average() * 10, MidpointRounding.AwayFromZero) / 10
            : null;

        return new MitgliederStatistikDto(
            aktiveMitglieder.Count,
            Gruppieren(aktiveMitglieder, m => m.Geschlecht?.Wert ?? "Unbekannt"),
            AltersstrukturSortiert(aktiveMitglieder.Select(m => m.Geburtsdatum), heute),
            Gruppieren(aktiveMitglieder, m => m.Mitgliedsstatus.Wert),
            Gruppieren(aktiveMitglieder, m => m.Register?.Wert ?? "Kein Register"),
            instrumenteJeVortragsart,
            durchschnittlicheZugehoerigkeitsjahre,
            MitgliederEntwicklungBerechnen(alleMitglieder.Select(m => (m.Eintrittsdatum, m.Austrittsdatum))),
            // Nur wer eine Groesse hinterlegt hat, zaehlt mit - eine Sammelbestellung soll
            // nicht raten, und "ohne Angabe" waere als Bestellposten sinnlos.
            Gruppieren(aktiveMitglieder.Where(m => m.Jackengroesse is not null), m => m.Jackengroesse!.Wert),
            Gruppieren(aktiveMitglieder.Where(m => m.Hosengroesse is not null), m => m.Hosengroesse!.Wert));
    }

    public async Task<AusruestungsStatistikDto> GetAusruestungsStatistik()
    {
        var gegenstaende = await db.Ausruestungsgegenstaende.AsNoTracking().Include(g => g.Ausruestungstyp).ToListAsync();

        var imLager = 0;
        var ausgegeben = 0;
        var ausgemustert = 0;
        var anschaffungswertGesamtCent = 0;
        var jeTypMap = new Dictionary<string, (int Anzahl, int AnschaffungswertCent)>();

        foreach (var gegenstand in gegenstaende)
        {
            if (gegenstand.Ausgemustert) ausgemustert += 1;
            else if (gegenstand.AusgegebenAnMitgliedId is not null) ausgegeben += 1;
            else imLager += 1;

            if (!gegenstand.Ausgemustert)
            {
                anschaffungswertGesamtCent += gegenstand.AnschaffungspreisCent ?? 0;
                var eintrag = jeTypMap.GetValueOrDefault(gegenstand.Ausruestungstyp.Wert);
                eintrag.Anzahl += 1;
                eintrag.AnschaffungswertCent += gegenstand.AnschaffungspreisCent ?? 0;
                jeTypMap[gegenstand.Ausruestungstyp.Wert] = eintrag;
            }
        }

        return new AusruestungsStatistikDto(
            gegenstaende.Count, imLager, ausgegeben, ausgemustert, anschaffungswertGesamtCent,
            jeTypMap.Select(kv => new AusruestungsTypWert(kv.Key, kv.Value.Anzahl, kv.Value.AnschaffungswertCent)).ToList());
    }

    public async Task<NotenarchivStatistikDto> GetNotenarchivStatistik()
    {
        var musikstuecke = await db.Musikstuecke.AsNoTracking().Include(m => m.Genre).Include(m => m.Vortragsart).ToListAsync();

        return new NotenarchivStatistikDto(
            musikstuecke.Count,
            musikstuecke.Count(m => m.Repertoire),
            [.. Gruppieren(musikstuecke, m => m.Genre?.Wert ?? OhneGenre)
                .OrderBy(e => e.Label == OhneGenre)
                .ThenByDescending(e => e.Anzahl)
                .ThenBy(e => e.Label, StringComparer.Ordinal)],
            Gruppieren(musikstuecke, m => m.Vortragsart.Wert),
            Gruppieren(musikstuecke, m => m.Schwierigkeitsgrad is not null ? m.Schwierigkeitsgrad.Value.ToString() : "Unbekannt")
                .OrderBy(e => e.Label == "Unbekannt" ? int.MaxValue : int.Parse(e.Label))
                .ToList());
    }

    public async Task<TerminStatistikDto> GetTerminStatistik()
    {
        var termine = await db.Termine.AsNoTracking()
            .Include(t => t.Terminart)
            .Include(t => t.Rechnung)
            .Include(t => t.TerminMindestbesetzung).ThenInclude(m => m.Instrumententyp)
            .Include(t => t.TerminZusage.Where(z => z.Status == ZusageStatus.ZUGESAGT)).ThenInclude(z => z.Mitglied).ThenInclude(m => m.Instrumentenzuordnung)
            .OrderByDescending(t => t.Datum)
            .ToListAsync();
        var kunden = await db.Kunden.AsNoTracking().ToListAsync();

        var termineEingabe = termine.Select(t => new TerminStatistikEingabe(
            t.Id, t.Bezeichnung, t.Datum, t.OeffentlichSichtbar, t.PreisCent, t.Terminart.Wert,
            t.TerminMindestbesetzung.Select(m => new MindestbesetzungEingabe(m.InstrumententypId, m.Instrumententyp.Wert, m.Stimme, m.Anzahl)).ToList(),
            t.TerminZusage.Select(z => new ZusageMitgliedEingabe(
                z.MitgliedId, z.Mitglied.Instrumentenzuordnung.Select(i => new InstrumentenzuordnungEingabe(i.InstrumententypId, i.Stimme)).ToList())).ToList(),
            t.Status, t.Rechnung?.Status))
            .ToList();
        // Kunde.CreatedAt ist - anders als Termin.Datum (UTC-Mitternacht eines Kalendertags) -
        // ein echter Zeitstempel; ohne Umrechnung nach Europe/Berlin wuerde ein kurz nach
        // Mitternacht (Berlin) angelegter Kunde noch im Vorjahresbalken landen.
        var kundenEingabe = kunden.Select(k => new KundeStatistikEingabe(
            k.Status, Zeitzone.NachBerlin(k.CreatedAt))).ToList();

        return StatistikTermine.Berechnen(termineEingabe, kundenEingabe);
    }

    public async Task<ZuverlaessigkeitStatistikDto> GetZuverlaessigkeitStatistik()
    {
        var (alleZusagen, anwesenheitSet) = await LadeZuverlaessigkeit();
        return Zuverlaessigkeit(alleZusagen, anwesenheitSet);
    }

    /// <summary>Returns the invitations behind a member's quota.</summary>
    /// <param name="mitgliedId">The member.</param>
    /// <param name="art">Which invitations are listed.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the invitations.</returns>
    /// <exception cref="HttpFehler">The member does not exist.</exception>
    public async Task<ZusagenDetailDto> GetZusagenDetail(int mitgliedId, ZusagenDetailArt art)
    {
        var mitglied = await db.Mitglieder.AsNoTracking().FirstOrDefaultAsync(m => m.Id == mitgliedId)
            ?? throw HttpFehler.NichtGefunden("Das Mitglied wurde nicht gefunden.");
        var (alleZusagen, anwesenheitSet) = await LadeZuverlaessigkeit();
        var statistik = Zuverlaessigkeit(alleZusagen, anwesenheitSet);

        // Dieselbe Reihenfolge und dieselbe Auswahl wie in der Liste, aus der man kommt.
        var liste = art == ZusagenDetailArt.Fehlt
            ? statistik.NoShowQuoteJeMitglied.Where(m => m.Zaehler > 0).ToList()
            : statistik.ZusageQuoteJeMitglied.Where(m => m.Nenner > 0).ToList();
        var stelle = liste.FindIndex(m => m.MitgliedId == mitgliedId);

        var zeilen = alleZusagen
            .Where(z => z.MitgliedId == mitgliedId && z.Termin.Status.IstDurchgefuehrt()
                && (art == ZusagenDetailArt.Zusagen || z.Status == ZusageStatus.ZUGESAGT))
            .OrderByDescending(z => z.Termin.Datum).ThenByDescending(z => z.TerminId)
            .Select(z => new ZusageDetailZeileDto(
                z.TerminId, z.Termin.Datum, z.Termin.Bezeichnung, z.Status, anwesenheitSet.Contains((z.TerminId, z.MitgliedId))))
            .ToList();
        var zaehler = art == ZusagenDetailArt.Fehlt
            ? zeilen.Count(z => !z.Anwesend)
            : zeilen.Count(z => z.Status == ZusageStatus.ZUGESAGT);

        return new ZusagenDetailDto(
            mitglied.Id, $"{mitglied.Vorname} {mitglied.Nachname}", zaehler, zeilen.Count,
            stelle > 0 ? liste[stelle - 1].MitgliedId : null,
            stelle >= 0 && stelle < liste.Count - 1 ? liste[stelle + 1].MitgliedId : null,
            zeilen);
    }

    /// <summary>Loads the invitations and attendances that the reliability figures are based on.</summary>
    /// <returns>A task that represents the asynchronous operation. The task result contains both sets.</returns>
    private async Task<(List<TerminZusage> Zusagen, HashSet<(int TerminId, int MitgliedId)> Anwesenheiten)> LadeZuverlaessigkeit()
    {
        // Nur Termine, deren Terminart fuer Statistiken gedacht ist - interne Termine
        // (Feiern u.ae.) verfaelschen die Zuverlaessigkeit. Termine ohne Zusagesaetze
        // zaehlen von selbst nicht: die Grundlage sind die Saetze.
        var zusagen = await db.TerminZusagen.AsNoTracking()
            .Where(z => z.Termin.Terminart.FuerStatistik)
            .Include(z => z.Mitglied)
            .Include(z => z.Termin)
            .ToListAsync();
        var anwesenheiten = (await db.TerminAnwesenheiten.AsNoTracking().ToListAsync())
            .Select(a => (a.TerminId, a.MitgliedId)).ToHashSet();
        return (zusagen, anwesenheiten);
    }

    /// <summary>Calculates the reliability figures from the loaded sets.</summary>
    /// <param name="alleZusagen">The invitations.</param>
    /// <param name="anwesenheiten">The attendances.</param>
    /// <returns>The figures.</returns>
    private static ZuverlaessigkeitStatistikDto Zuverlaessigkeit(
        IReadOnlyList<TerminZusage> alleZusagen, IReadOnlySet<(int TerminId, int MitgliedId)> anwesenheiten) =>
        StatistikZuverlaessigkeit.Berechnen(
            [.. alleZusagen.Select(z => new ZusageZuverlaessigkeitEingabe(
                z.TerminId, z.MitgliedId, z.Status, z.Termin.Status, $"{z.Mitglied.Vorname} {z.Mitglied.Nachname}",
                z.Mitglied.Austrittsdatum is null && z.Mitglied.NimmtAnSpielterminenTeil))],
            anwesenheiten);

    /// <summary>Returns the key figures per calendar year, newest first.</summary>
    /// <returns>A task that represents the asynchronous operation. The task result contains one entry per year.</returns>
    public async Task<List<JahresUeberblickDto>> GetJahresUeberblick()
    {
        var termine = await db.Termine.AsNoTracking()
            .Select(t => new JahrTerminEingabe(t.Datum, t.Status, t.PreisCent, t.Rechnung == null ? null : t.Rechnung.Status))
            .ToListAsync();
        var zusagen = await db.TerminZusagen.AsNoTracking()
            .Where(z => z.Termin.Terminart.FuerStatistik)
            .Select(z => new JahrZusageEingabe(z.Termin.Datum.Year, z.TerminId, z.MitgliedId, z.Status, z.Termin.Status))
            .ToListAsync();
        var anwesenheiten = (await db.TerminAnwesenheiten.AsNoTracking().ToListAsync())
            .Select(a => (a.TerminId, a.MitgliedId)).ToHashSet();
        var mitglieder = await db.Mitglieder.AsNoTracking()
            .Select(m => new { m.Eintrittsdatum, m.Austrittsdatum })
            .ToListAsync();

        return StatistikJahre.Berechnen(termine, zusagen, anwesenheiten,
            [.. mitglieder.Select(m => (m.Eintrittsdatum, m.Austrittsdatum))], Zeitzone.NachBerlin(DateTime.UtcNow));
    }

    /// Das Amt, das die Ausbilderverguetung ausloest. Bis zum 2026-09-15 war das ein
    /// eigenes Kennzeichen am Mitglied (`istAusbilder`); es ist in dieses Amt aufgegangen.
    public const string Ausbilderamt = "Ausbilder";

    public async Task<ProbenplanungStatistikDto> GetProbenplanungStatistik()
    {
        var probenreihen = await db.Probenreihen.AsNoTracking()
            .Include(p => p.Einzelprobe).ThenInclude(e => e.ProbenAnwesenheit)
            .ToListAsync();
        // Nur wer in mindestens einer Reihe ist - alle anderen kaemen ohnehin mit leeren
        // Zahlen. Das Ausbilder-Merkmal haengt seit dem 2026-09-15 am Amt "Ausbilder"
        // (Stammdatenkategorie "aemter") statt an einem eigenen Kennzeichen; wird das Amt
        // umbenannt, bleibt die Verguetungsliste leer - deshalb steht der Name hier als
        // benannte Konstante und nicht als Zeichenkette mitten im Ausdruck.
        var mitglieder = await db.Mitglieder.AsNoTracking()
            .Include(m => m.MitgliedProbenreihe)
            .Include(m => m.MitgliedAmt).ThenInclude(z => z.Amt)
            .Where(m => m.MitgliedProbenreihe.Count > 0)
            .ToListAsync();

        var probenreihenEingabe = probenreihen.Select(p => new ProbenreiheStatistikEingabe(
            p.Id, p.Wert,
            p.Einzelprobe.Select(e => new EinzelprobeStatistikEingabe(e.Status, e.Datum, e.ProbenAnwesenheit.Select(a => a.MitgliedId).ToHashSet())).ToList()))
            .ToList();
        var mitgliederEingabe = mitglieder.Select(m => new MitgliedProbenplanungEingabe(
            m.Id, $"{m.Vorname} {m.Nachname}",
            [.. m.MitgliedProbenreihe.Select(z => z.ProbenreiheId)],
            m.MitgliedAmt.Any(z => z.Amt.Wert == Ausbilderamt), m.Austrittsdatum is null))
            .ToList();

        return StatistikProbenplanung.Berechnen(probenreihenEingabe, mitgliederEingabe);
    }

    public async Task<MitgliedZusageStatistikDto> GetMitgliedZusageStatistik(int mitgliedId)
    {
        var zusagen = await db.TerminZusagen.AsNoTracking()
            .Where(z => z.MitgliedId == mitgliedId
                && (z.Termin.Status == TerminStatus.DURCHGEFUEHRT || z.Termin.Status == TerminStatus.ABGESCHLOSSEN)
                && z.Termin.Terminart.FuerStatistik)
            .Include(z => z.Termin)
            .ToListAsync();
        var anwesenheitSet = (await db.TerminAnwesenheiten.AsNoTracking().Where(a => a.MitgliedId == mitgliedId).ToListAsync())
            .Select(a => a.TerminId).ToHashSet();

        var eingabe = zusagen.Select(z => new ZusageMitgliedStatistikEingabe(z.TerminId, z.Status, z.Termin.Status, z.Termin.Datum)).ToList();

        return StatistikMitglied.Berechnen(eingabe, anwesenheitSet);
    }

    public async Task<KundeAuftrittsStatistikDto> GetKundeAuftrittsStatistik(int kundeId)
    {
        var termine = await db.Termine.AsNoTracking()
            .Where(t => t.KundeId == kundeId)
            .Include(t => t.Terminart)
            .Include(t => t.Rechnung)
            .OrderBy(t => t.Datum)
            .ToListAsync();

        var eingabe = termine.Select(t => new TerminKundeStatistikEingabe(t.Datum, t.Status, t.PreisCent, t.Terminart.Wert, t.Rechnung?.Status)).ToList();

        return StatistikKunde.Berechnen(eingabe);
    }

    /// Der Schluessel der Stammdatenkategorie, aus der die Vortragsarten kommen. Als
    /// benannte Konstante aus demselben Grund wie `Ausbilderamt` weiter unten.
    public const string Vortragsartenkategorie = "vortragsarten";

    /// <summary>
    /// Eine Instrumentenverteilung JE VORTRAGSART statt einer einzigen ueber alles.
    ///
    /// Bis v3.1.10 lief eine flache Schleife ueber alle Zuordnungen - und weil ein
    /// Mitglied je Vortragsart eine eigene Zuordnung hat (Marsch: Floete, Konzert:
    /// Marimba), zaehlte dieselbe Person mehrfach. Am echten Bestand vom 2026-09-16
    /// standen 62 Balkenanteile fuer 31 Mitglieder: jeder genau doppelt.
    ///
    /// Je Vortragsart gibt es hoechstens eine Zuordnung je Mitglied (Unique-Index
    /// `mitgliedId, vortragsartId`), die Zaehlung ist dort also eindeutig. Wer in einer
    /// Vortragsart nichts hinterlegt hat, faellt nicht heraus, sondern landet unter
    /// `OhneZuordnung` - nur so summiert sich jede Verteilung auf die Mitgliederzahl und
    /// laesst sich mit den uebrigen vergleichen.
    /// </summary>
    private static List<InstrumenteJeVortragsart> InstrumenteJeVortragsartBerechnen(
        IReadOnlyList<Mitglied> mitglieder, IReadOnlyList<string> vortragsarten)
    {
        var ergebnis = new List<InstrumenteJeVortragsart>();
        foreach (var vortragsart in vortragsarten)
        {
            var verteilung = Gruppieren(
                mitglieder.Select(m => m.Instrumentenzuordnung.FirstOrDefault(z => z.Vortragsart.Wert == vortragsart)),
                z => z?.Instrumententyp.Wert ?? InstrumenteJeVortragsart.OhneZuordnung);
            // Groesster Balken zuerst, der Sammeleintrag immer zuletzt - er ist keine
            // Besetzung, sondern das, was fehlt, und gehoert nicht zwischen die Instrumente.
            ergebnis.Add(new InstrumenteJeVortragsart(vortragsart,
                [.. verteilung
                    .OrderBy(e => e.Label == InstrumenteJeVortragsart.OhneZuordnung)
                    .ThenByDescending(e => e.Anzahl)
                    .ThenBy(e => e.Label, StringComparer.Ordinal)]));
        }
        return ergebnis;
    }

    private static List<VerteilungsEintrag> Gruppieren<T>(IEnumerable<T> items, Func<T, string> labelFn)
    {
        var zaehler = new Dictionary<string, int>();
        foreach (var item in items)
        {
            var label = labelFn(item);
            zaehler[label] = zaehler.GetValueOrDefault(label) + 1;
        }
        return zaehler.Select(kv => new VerteilungsEintrag(kv.Key, kv.Value)).ToList();
    }

    private static List<VerteilungsEintrag> AltersstrukturSortiert(IEnumerable<DateTime?> geburtsdaten, DateTime heute)
    {
        var roh = Gruppieren(geburtsdaten, g => Altersgruppe(g, heute));
        var rohMap = roh.ToDictionary(e => e.Label, e => e.Anzahl);
        return AltersgruppenReihenfolge.Where(rohMap.ContainsKey).Select(label => new VerteilungsEintrag(label, rohMap[label])).ToList();
    }

    private static string Altersgruppe(DateTime? geburtsdatum, DateTime heute)
    {
        if (geburtsdatum is null) return "Unbekannt";
        var g = geburtsdatum.Value;
        var alter = heute.Year - g.Year;
        var nochNichtGehabt = heute.Month < g.Month || (heute.Month == g.Month && heute.Day < g.Day);
        if (nochNichtGehabt) alter -= 1;
        if (alter < 18) return "unter 18";
        if (alter <= 30) return "18–30";
        if (alter <= 45) return "31–45";
        if (alter <= 60) return "46–60";
        return "über 60";
    }

    private static List<MitgliederEntwicklungEintrag> MitgliederEntwicklungBerechnen(IEnumerable<(DateTime? Eintrittsdatum, DateTime? Austrittsdatum)> mitglieder)
    {
        var eintritteJeJahr = new Dictionary<int, int>();
        var austritteJeJahr = new Dictionary<int, int>();
        foreach (var (eintrittsdatum, austrittsdatum) in mitglieder)
        {
            if (eintrittsdatum is not null)
                eintritteJeJahr[eintrittsdatum.Value.Year] = eintritteJeJahr.GetValueOrDefault(eintrittsdatum.Value.Year) + 1;
            if (austrittsdatum is not null && eintrittsdatum is not null)
                austritteJeJahr[austrittsdatum.Value.Year] = austritteJeJahr.GetValueOrDefault(austrittsdatum.Value.Year) + 1;
        }

        var jahre = eintritteJeJahr.Keys.Union(austritteJeJahr.Keys).OrderBy(j => j).ToList();
        var laufenderBestand = 0;
        var ergebnis = new List<MitgliederEntwicklungEintrag>();
        foreach (var jahr in jahre)
        {
            var eintritte = eintritteJeJahr.GetValueOrDefault(jahr);
            var austritte = austritteJeJahr.GetValueOrDefault(jahr);
            laufenderBestand += eintritte - austritte;
            ergebnis.Add(new MitgliederEntwicklungEintrag(jahr, eintritte, austritte, laufenderBestand));
        }
        return ergebnis;
    }
}
