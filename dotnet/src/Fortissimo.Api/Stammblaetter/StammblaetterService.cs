using Fortissimo.Api.Common;
using Fortissimo.Api.Pdf;
using Fortissimo.Api.Statistik;
using Fortissimo.Api.Vereinsdaten;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Stammblaetter;

/// <summary>
/// Stellt die Stammblätter zusammen: lädt die verbundenen Daten und übersetzt sie in die
/// Abschnitte, die <see cref="PdfService"/> setzt. Der Erzeuger kennt die Fachlichkeit
/// nicht - dieselbe Trennung wie beim Spielauftrag.
///
/// **Zweck ist die Übersicht für die Vereinsarbeit** (Entscheidung des Nutzers vom
/// 2026-09-16), nicht die Datenauskunft nach Art. 15 DSGVO. Deshalb steht hier bewusst
/// nicht alles Gespeicherte: Benachrichtigungseinstellung und verknüpftes Benutzerkonto
/// gehören zur Kontoverwaltung. Und die Beteiligung steht als **Quote**, nicht als
/// Terminliste - ein Mitglied hat im Schnitt rund 280 Zusagen.
/// </summary>
public sealed class StammblaetterService(
    FortissimoDbContext db,
    VereinsdatenService vereinsdaten,
    StatistikService statistik,
    PdfService pdf)
{
    public async Task<byte[]> MitgliederStammblaetter(IReadOnlyList<int> ids)
    {
        var verein = await vereinsdaten.FuerDruck();
        var heute = Zeitzone.NachBerlin(DateTime.UtcNow);

        var mitglieder = await db.Mitglieder.AsNoTracking()
            .Where(m => ids.Contains(m.Id))
            .Include(m => m.Anrede)
            .Include(m => m.Geschlecht)
            .Include(m => m.Mitgliedsstatus)
            .Include(m => m.Register)
            .Include(m => m.Jackengroesse)
            .Include(m => m.Hosengroesse)
            .Include(m => m.Instrumentenzuordnung).ThenInclude(z => z.Instrumententyp)
            .Include(m => m.Instrumentenzuordnung).ThenInclude(z => z.Vortragsart)
            .Include(m => m.MitgliedAmt).ThenInclude(a => a.Amt)
            .Include(m => m.MitgliedProbenreihe).ThenInclude(p => p.Probenreihe)
            .Include(m => m.Ausruestungsgegenstand).ThenInclude(a => a.Ausruestungstyp)
            .Include(m => m.ErziehungsberechtigungKind).ThenInclude(e => e.Erziehungsberechtigter)
            .ToListAsync();

        // In der Reihenfolge der übergebenen Ids, nicht in der der Datenbank: Wer eine
        // Auswahl aus einer sortierten Liste druckt, erwartet sie in derselben Folge.
        var nachId = mitglieder.ToDictionary(m => m.Id);
        var blaetter = new List<MitgliedStammblattData>();
        foreach (var id in ids)
        {
            if (!nachId.TryGetValue(id, out var mitglied)) continue;
            blaetter.Add(await MitgliedBlatt(mitglied, verein, heute));
        }

        if (blaetter.Count == 0) throw HttpFehler.NichtGefunden("Kein Mitglied zu den angegebenen Nummern gefunden");
        return pdf.RenderMitgliedStammblaetter(blaetter);
    }

    private async Task<MitgliedStammblattData> MitgliedBlatt(Mitglied m, VereinsdatenFuerDruck verein, DateTime heute)
    {
        var zusagen = await statistik.GetMitgliedZusageStatistik(m.Id);

        var abschnitte = new List<StammblattAbschnitt>
        {
            new("Person", Zeilen(
                ("Anrede", m.Anrede?.Wert),
                ("Geburtsdatum", MitAlter(m.Geburtsdatum, heute)),
                ("Geschlecht", m.Geschlecht?.Wert))),

            new("Anschrift und Kontakt", Zeilen(
                ("Straße", m.Strasse),
                ("Ort", Briefkopf.Zusammen([m.Plz, m.Ort], " ") is { Length: > 0 } o ? o : null),
                ("Telefon", m.Telefon),
                ("E-Mail", m.Email))),

            new("Mitgliedschaft", Zeilen(
                ("Status", m.Mitgliedsstatus.Wert),
                ("Eintritt", MitDauer(m.Eintrittsdatum, m.Austrittsdatum ?? heute)),
                ("Austritt", m.Austrittsdatum is { } aus ? Datumsformat.Tagesdatum(aus) : null),
                ("Register", m.Register?.Wert),
                ("Spieltermine", m.NimmtAnSpielterminenTeil ? "nimmt teil" : "nimmt nicht teil"))),

            // Je Vortragsart eine Zeile - dieselbe Aufteilung wie in der Statistik, wo eine
            // Person sonst mehrfach zählte.
            new("Instrumente", [.. m.Instrumentenzuordnung
                .OrderBy(z => z.Vortragsart.Sortierung)
                .Select(z => new StammblattZeile(z.Vortragsart.Wert, $"{z.Instrumententyp.Wert}, {z.Stimme}. Stimme"))]),

            new("Ämter", AlsEineZeile("Ämter", m.MitgliedAmt.Select(a => a.Amt.Wert).OrderBy(x => x))),

            new("Probenreihen", AlsEineZeile("Probenreihen",
                m.MitgliedProbenreihe.Select(p => p.Probenreihe.Wert).OrderBy(x => x))),

            // Nur, was tatsächlich draußen ist: Ausgemustertes und Zurückgegebenes gehört
            // nicht auf ein Blatt, das sagt, wofür die Person geradesteht.
            new("Ausgegebene Ausrüstung", [.. m.Ausruestungsgegenstand
                .Where(a => !a.Ausgemustert)
                .OrderBy(a => a.Ausruestungstyp.Wert)
                .Select(a => new StammblattZeile(a.Ausruestungstyp.Wert, Ausruestungszeile(a)))]),

            new("Erziehungsberechtigte", [.. m.ErziehungsberechtigungKind
                .Select(e => new StammblattZeile(
                    e.Erziehungsberechtigter.Vorname + " " + e.Erziehungsberechtigter.Nachname,
                    Briefkopf.Zusammen([e.Erziehungsberechtigter.Telefon, e.Erziehungsberechtigter.Email])))]),

            new("Konfektionsgrößen", Zeilen(
                ("Jacke", m.Jackengroesse?.Wert),
                ("Hose", m.Hosengroesse?.Wert))),

            new("Beteiligung", Zeilen(
                ("Zusagequote", Quote(zusagen.ZusageQuote, $"{zusagen.Zugesagt} von {zusagen.Moeglich} Terminen")),
                ("Teilnahmequote", Quote(zusagen.TeilnahmeQuote, $"{zusagen.Teilgenommen} von {zusagen.Durchgefuehrt} durchgeführten")))),
        };

        var untertitel = Briefkopf.Zusammen(
            [string.IsNullOrWhiteSpace(m.Mitgliedsnummer) ? null : $"Mitgliedsnummer {m.Mitgliedsnummer}",
             m.Mitgliedsstatus.Wert]);

        return new MitgliedStammblattData(verein, $"{m.Vorname} {m.Nachname}",
            untertitel, abschnitte, heute);
    }

    public async Task<byte[]> KundenStammblaetter(IReadOnlyList<int> ids)
    {
        var verein = await vereinsdaten.FuerDruck();
        var heute = Zeitzone.NachBerlin(DateTime.UtcNow);

        var kunden = await db.Kunden.AsNoTracking()
            .Where(k => ids.Contains(k.Id))
            .Include(k => k.Termin).ThenInclude(t => t.Terminart)
            .ToListAsync();

        var nachId = kunden.ToDictionary(k => k.Id);
        var blaetter = new List<KundeStammblattData>();
        foreach (var id in ids)
        {
            if (!nachId.TryGetValue(id, out var kunde)) continue;
            blaetter.Add(await KundeBlatt(kunde, verein, heute));
        }

        if (blaetter.Count == 0) throw HttpFehler.NichtGefunden("Kein Kunde zu den angegebenen Nummern gefunden");
        return pdf.RenderKundeStammblaetter(blaetter);
    }

    private async Task<KundeStammblattData> KundeBlatt(Kunde k, VereinsdatenFuerDruck verein, DateTime heute)
    {
        var auftritte = await statistik.GetKundeAuftrittsStatistik(k.Id);

        var abschnitte = new List<StammblattAbschnitt>
        {
            new("Kontakt", Zeilen(
                ("Ansprechpartner", k.Ansprechpartner),
                ("Straße", k.Strasse),
                ("Ort", Briefkopf.Zusammen([k.Plz, k.Ort], " ") is { Length: > 0 } o ? o : null),
                ("Telefon", k.Telefon),
                ("E-Mail", k.Email))),

            new("Standardangaben für Auftritte", Zeilen(
                ("Auftrittsort", MitUhrzeit(k.StandardAuftrittsort, k.StandardAuftrittsortUhrzeit)),
                ("Treffpunkt", MitUhrzeit(k.StandardTreffpunkt, k.StandardTreffpunktUhrzeit)),
                ("Dauer gesamt", Minuten(k.StandardDauerGesamtMinuten)),
                ("Dauer Auftritt", Minuten(k.StandardDauerAuftrittMinuten)),
                ("Ablaufplan", k.StandardAblaufplan))),

            new("Zusammenfassung", Zeilen(
                ("Auftritte", auftritte.AnzahlTermine == 0 ? null : $"{auftritte.AnzahlTermine} ({auftritte.Durchgefuehrt} durchgeführt)"),
                ("Umsatz gesamt", auftritte.UmsatzGesamtCent == 0 ? null : Euro(auftritte.UmsatzGesamtCent)),
                ("Erster Auftritt", auftritte.ErsterTermin),
                ("Letzter Auftritt", auftritte.LetzterTermin))),
        };

        // Absteigend: Der jüngste Auftritt steht oben, das ist der, nach dem gefragt wird.
        var liste = k.Termin
            .OrderByDescending(t => t.Datum)
            .Select(t => new KundeAuftrittZeile(t.Datum, t.Bezeichnung, Terminstatus(t.Status),
                t.PreisCent is { } cent ? Euro(cent) : "—"))
            .ToList();

        return new KundeStammblattData(verein, k.Name, Kundenstatus(k.Status), abschnitte, liste, heute);
    }

    // --- Kleinkram, der sonst den Ablauf oben unleserlich machen würde -----------------

    /// Nimmt nur die Zeilen mit Wert. Ein Blatt, auf dem „Telefon: —" steht, sagt weniger
    /// als eines, auf dem die Zeile gar nicht erscheint.
    private static List<StammblattZeile> Zeilen(params (string Bezeichnung, string? Wert)[] paare) =>
        [.. paare.Where(p => !string.IsNullOrWhiteSpace(p.Wert))
                 .Select(p => new StammblattZeile(p.Bezeichnung, p.Wert!))];

    /// Ämter und Probenreihen sind kurze Aufzählungen - sie als einzelne Zeilen zu setzen
    /// bläht das Blatt auf, ohne mehr zu sagen.
    private static List<StammblattZeile> AlsEineZeile(string bezeichnung, IEnumerable<string> werte)
    {
        var text = string.Join(" · ", werte);
        return text.Length == 0 ? [] : [new StammblattZeile(bezeichnung, text)];
    }

    private static string? MitAlter(DateTime? geburtsdatum, DateTime heute)
    {
        if (geburtsdatum is not { } g) return null;
        var alter = heute.Year - g.Year;
        if (heute.Month < g.Month || (heute.Month == g.Month && heute.Day < g.Day)) alter -= 1;
        return $"{Datumsformat.Tagesdatum(g)} ({alter} Jahre)";
    }

    private static string? MitDauer(DateTime? beginn, DateTime ende)
    {
        if (beginn is not { } b) return null;
        var jahre = (int)((ende - b).TotalDays / 365.25);
        return jahre < 1 ? Datumsformat.Tagesdatum(b) : $"{Datumsformat.Tagesdatum(b)} ({jahre} Jahre)";
    }

    private static string Ausruestungszeile(Ausruestungsgegenstand a) => Briefkopf.Zusammen(
        [string.IsNullOrWhiteSpace(a.Auspraegung) ? null : a.Auspraegung,
         string.IsNullOrWhiteSpace(a.Inventarnummer) ? null : $"Inv. {a.Inventarnummer}",
         a.Ausgabedatum is { } seit ? $"seit {Datumsformat.Tagesdatum(seit)}" : null]);

    private static string? MitUhrzeit(string? ort, string? uhrzeit) =>
        string.IsNullOrWhiteSpace(ort) ? null
        : string.IsNullOrWhiteSpace(uhrzeit) ? ort : $"{ort}, {uhrzeit} Uhr";

    private static string? Minuten(int? m) => m is null ? null : $"{m} Minuten";

    private static string? Quote(double? quote, string absolut) =>
        quote is null ? null : $"{Math.Round(quote.Value * 100)} % ({absolut})";

    private static string Euro(int cent) =>
        (cent / 100m).ToString("F2", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + " €";

    private static string Kundenstatus(KundeStatus status) =>
        status == KundeStatus.KUNDE ? "Kunde" : "Erstanfrage";

    private static string Terminstatus(TerminStatus status) => status switch
    {
        TerminStatus.DURCHGEFUEHRT => "durchgeführt",
        TerminStatus.ABGESCHLOSSEN => "abgeschlossen",
        TerminStatus.BESTAETIGT => "bestätigt",
        TerminStatus.STORNIERT => "storniert",
        _ => "angefragt",
    };
}
