using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Demodaten;

/// Erzeugt einen vollstaendigen, erfundenen Vereinsbestand fuer ein Demosystem.
///
/// **Zweck:** Etwas vorfuehren, ohne echte Mitgliederdaten herzuzeigen. Jede Seite der
/// Anwendung soll etwas zu zeigen haben - eine Demo, in der die Statistik leer bleibt oder
/// das Notenarchiv drei Zeilen hat, fuehrt nichts vor.
///
/// **Alles Erfundene steht in `Erfundeneswelt`**, nicht hier. Diese Klasse wuerfelt und
/// verknuepft, sie erfindet keine Namen.
///
/// **Der Zufall hat einen festen Startwert.** Zweimal laufen lassen ergibt denselben
/// Bestand: Wer in einer Vorfuehrung auf "Merle Kruse, Böhmflöte, 2. Stimme" zeigt, findet
/// sie beim naechsten Mal wieder. Ohne festen Startwert waere jede Demo eine andere, und
/// ein Fehlerbericht aus der Demo liesse sich nicht nachstellen.
public sealed partial class Demobestand(FortissimoDbContext db)
{
    /// Der Startwert. Eine beliebige, aber feste Zahl - siehe oben.
    private readonly Random zufall = new(20260918);

    /// Heute, auf den Kalendertag gerundet. Alle Zeitraeume haengen daran, damit die Demo
    /// auch in einem Jahr noch "aktuelle" Termine zeigt und nicht in der Vergangenheit
    /// stecken bleibt.
    private static DateTime Heute => DateTime.UtcNow.Date;

    private readonly Dictionary<string, StammdatenWert> werte = [];
    private readonly List<Mitglied> mitglieder = [];
    private readonly List<Kunde> kunden = [];
    private readonly List<Terminart> terminarten = [];
    private readonly List<Instrumententyp> instrumententypen = [];
    private readonly List<Probenreihe> probenreihen = [];

    public sealed record Bericht(Dictionary<string, int> Angelegt);

    public async Task<Bericht> Erzeuge(CancellationToken abbruch)
    {
        await RaeumeSeedbeispieleWeg(abbruch);
        await LegeStammdatenAn(abbruch);
        await LegeVereinsdatenAn(abbruch);
        await LegeInstrumententypenAn(abbruch);
        await LegeProbenreihenAn(abbruch);
        await LegeMitgliederAn(abbruch);
        await LegeKundenAn(abbruch);
        await LegeTerminartenAn(abbruch);
        await LegeMusikstueckeAn(abbruch);
        await LegeAusruestungAn(abbruch);
        await LegeTermineAn(abbruch);
        await LegeEinzelprobenAn(abbruch);
        await LegeAbrechnungAn(abbruch);
        await SchliesseAlteTermineAb(abbruch);

        return new Bericht(new Dictionary<string, int>
        {
            ["Mitglieder"] = await db.Mitglieder.CountAsync(abbruch),
            ["davon mit Instrument"] = await db.Instrumentenzuordnungen.Select(i => i.MitgliedId).Distinct().CountAsync(abbruch),
            ["Ämter vergeben"] = await db.MitgliedAemter.CountAsync(abbruch),
            ["Konten mit Mitglied"] = await db.Mitglieder.CountAsync(m => m.UserId != null, abbruch),
            ["Kunden"] = await db.Kunden.CountAsync(abbruch),
            ["Terminarten"] = await db.Terminarten.CountAsync(abbruch),
            ["Termine"] = await db.Termine.CountAsync(abbruch),
            ["Zusagen"] = await db.TerminZusagen.CountAsync(abbruch),
            ["Anwesenheiten"] = await db.TerminAnwesenheiten.CountAsync(abbruch),
            ["Probenreihen"] = await db.Probenreihen.CountAsync(abbruch),
            ["Einzelproben"] = await db.Einzelproben.CountAsync(abbruch),
            ["Probenanwesenheit"] = await db.ProbenAnwesenheiten.CountAsync(abbruch),
            ["Musikstücke"] = await db.Musikstuecke.CountAsync(abbruch),
            ["Ausrüstung"] = await db.Ausruestungsgegenstaende.CountAsync(abbruch),
            ["Rechnungen"] = await db.Rechnungen.CountAsync(abbruch),
            ["Spielaufträge"] = await db.Spielauftraege.CountAsync(abbruch),
        });
    }

    /// Die Beispiel-Terminarten und -Probenreihen des Seeds wegraeumen.
    ///
    /// Der Seed legt sie in eine leere Datenbank an (und das ist dort richtig: Ein neuer
    /// Verein soll nicht vor einer leeren Maske sitzen). Fuer die Demo sind sie im Weg -
    /// beim ersten Lauf standen "Hochzeit" zweimal und "Hauptprobe" zweimal da, weil der
    /// Seed und dieser Erzeuger beide etwas mit demselben Namen anlegten.
    ///
    /// **Gefahrlos**, weil dieses Werkzeug ohnehin nur gegen eine leere Datenbank laeuft:
    /// An diesen Zeilen kann noch kein Termin und kein Mitglied haengen. Stammdatenwerte
    /// bleiben unangetastet - dort prueft `Werte` auf den Namen und legt nur Fehlendes an.
    private async Task RaeumeSeedbeispieleWeg(CancellationToken abbruch)
    {
        await db.Terminarten.ExecuteDeleteAsync(abbruch);
        await db.Probenreihen.ExecuteDeleteAsync(abbruch);
        db.ChangeTracker.Clear();
    }

    // --- Stammdaten ------------------------------------------------------------

    /// Die Werte in den Kategorien, die der Seed als Struktur anlegt.
    ///
    /// Der Seed selbst legt seit v3.1.38 **keine** Beispielwerte mehr in eine belegte
    /// Datenbank; in eine leere schon. Diese Methode ist deshalb idempotent: Was schon da
    /// ist, wird wiederverwendet, statt ein zweites "aktiv" danebenzustellen.
    private async Task LegeStammdatenAn(CancellationToken abbruch)
    {
        await Werte("mitgliedsstatus", ["aktiv", "passiv", "Ehrenmitglied", "ausgetreten"], abbruch);
        await Werte("anreden", ["Herr", "Frau", "Familie"], abbruch);
        await Werte("geschlecht", ["männlich", "weiblich", "divers", "keine Angabe"], abbruch);
        await Werte("register-stimmlagen", Erfundeneswelt.Register, abbruch);
        await Werte("aemter", Erfundeneswelt.Aemter, abbruch);
        await Werte("vortragsarten", ["Marsch", "Konzert"], abbruch);
        await Werte("notengattungen", ["Marsch", "Choral", "Konzertstück", "Fanfare"], abbruch);
        await Werte("dateikategorien", ["Dokument", "Noten", "Foto"], abbruch);
        await Werte("ausruestungstypen", ["Instrument", "Uniformjacke", "Regenjacke", "Tragegestell", "Notenständer", "Notenhalter"], abbruch);

        string[] groessen = [.. new[] { "128", "134", "140", "146", "152", "158", "164" }.Select(g => $"Kinder {g}"),
                             .. new[] { "36", "38", "40", "42", "44", "46" }.Select(g => $"Damen {g}"),
                             .. new[] { "46", "48", "50", "52", "54", "56" }.Select(g => $"Herren {g}")];
        await Werte("jackengroessen", groessen, abbruch);
        await Werte("hosengroessen", groessen, abbruch);
    }

    private async Task Werte(string kategorieKey, IReadOnlyList<string> texte, CancellationToken abbruch)
    {
        var kategorie = await db.StammdatenKategorien.SingleOrDefaultAsync(k => k.Key == kategorieKey, abbruch)
            ?? throw new InvalidOperationException(
                $"Die Stammdaten-Kategorie '{kategorieKey}' fehlt. Sie gehört zur Struktur und wird "
                + "beim Start der Anwendung angelegt - lief das Backend gegen diese Datenbank schon einmal?");

        for (var i = 0; i < texte.Count; i++)
        {
            var vorhanden = await db.StammdatenWerte
                .SingleOrDefaultAsync(w => w.KategorieId == kategorie.Id && w.Wert == texte[i], abbruch);
            if (vorhanden is null)
            {
                vorhanden = new StammdatenWert { KategorieId = kategorie.Id, Wert = texte[i], Sortierung = i, Aktiv = true };
                db.StammdatenWerte.Add(vorhanden);
                await db.SaveChangesAsync(abbruch);
            }
            werte[$"{kategorieKey}/{texte[i]}"] = vorhanden;
        }
    }

    private int Wert(string kategorieKey, string text) => werte[$"{kategorieKey}/{text}"].Id;

    private async Task LegeVereinsdatenAn(CancellationToken abbruch)
    {
        var daten = await db.Vereinsdaten.SingleOrDefaultAsync(abbruch);
        if (daten is null)
        {
            daten = new Vereinsdaten { Id = 1 };
            db.Vereinsdaten.Add(daten);
        }

        daten.Name = Erfundeneswelt.Vereinsname;
        daten.Strasse = "Am Deich 12";
        daten.Plz = Erfundeneswelt.Plz;
        daten.Ort = Erfundeneswelt.Ort;
        daten.Telefon = "01234 5678-0";
        daten.Email = "vorstand@spielmannszug-musterstadt.example";
        daten.Webseite = "https://spielmannszug-musterstadt.example";
        daten.VertretenDurch = "Hauke Ahrens & Merle Kruse";
        daten.Steuernummer = "12/345/67890";
        daten.UmsatzsteuerProzent = 7;
        daten.BankName = "Sparkasse Musterstadt";
        daten.Iban = "DE02 1234 5678 0012 3456 78";
        daten.Bic = "MUSTDEXXX";
        await db.SaveChangesAsync(abbruch);

        await LegeDruckvorlagenAn(abbruch);
    }

    /// Die Texte auf Spielauftrag und Rechnung. Ohne sie druckt die Demo zwar, aber die
    /// Dokumente haetten keine Anrede und keinen Schluss - und der Reiter "Texte auf den
    /// Ausdrucken" in den Vereinsdaten stuende leer.
    private async Task LegeDruckvorlagenAn(CancellationToken abbruch)
    {
        foreach (var (art, einleitung, betreff) in new[]
        {
            (Dokumentart.SPIELAUFTRAG, Erfundeneswelt.MailtextSpielauftrag, "Spielauftrag für {termin}"),
            (Dokumentart.RECHNUNG, Erfundeneswelt.MailtextRechnung, "Rechnung {rechnungsnummer}"),
        })
        {
            if (await db.Druckvorlagen.AnyAsync(v => v.Dokumentart == art, abbruch)) continue;
            db.Druckvorlagen.Add(new Druckvorlage
            {
                Dokumentart = art,
                Einleitung = einleitung,
                Schluss = "Wir freuen uns auf die Zusammenarbeit.",
                MailBetreff = betreff,
                MailText = einleitung,
            });
        }
        await db.SaveChangesAsync(abbruch);
    }

    private async Task LegeInstrumententypenAn(CancellationToken abbruch)
    {
        var marsch = Wert("vortragsarten", "Marsch");
        var konzert = Wert("vortragsarten", "Konzert");

        foreach (var (name, _) in Erfundeneswelt.Instrumente)
        {
            var typ = new Instrumententyp { Wert = name, Sortierung = instrumententypen.Count, Aktiv = true };
            db.Instrumententypen.Add(typ);
            await db.SaveChangesAsync(abbruch);

            // Jedes Instrument spielt Marsch; die Melodieinstrumente auch Konzert. Das ist
            // der Grund, warum es die Vortragsart ueberhaupt gibt - die Besetzung eines
            // Konzerts sieht anders aus als die eines Umzugs.
            await VerknuepfeVortragsart(typ.Id, marsch, abbruch);
            if (name is "Böhmflöte" or "Piccoloflöte" or "Lyra" or "Marschtrommel")
                await VerknuepfeVortragsart(typ.Id, konzert, abbruch);

            instrumententypen.Add(typ);
        }
    }

    /// `InstrumententypVortragsart` hat kein DbSet - es ist die Verknuepfungstabelle ohne
    /// eigene Klasse (siehe `Namenskonvention`). Deshalb rohes SQL.
    private Task VerknuepfeVortragsart(int typId, int vortragsartId, CancellationToken abbruch) =>
        db.Database.ExecuteSqlAsync(
            $"""INSERT INTO "InstrumententypVortragsart" ("instrumententypId", "vortragsartId") VALUES ({typId}, {vortragsartId})""",
            abbruch);

    private async Task LegeProbenreihenAn(CancellationToken abbruch)
    {
        foreach (var (name, i) in new[] { "Hauptprobe", "Anfängerprobe", "Registerprobe Trommel" }.Select((n, i) => (n, i)))
        {
            var reihe = new Probenreihe { Wert = name, Sortierung = i, Aktiv = true };
            db.Probenreihen.Add(reihe);
            probenreihen.Add(reihe);
        }
        await db.SaveChangesAsync(abbruch);
    }

    // --- Personen --------------------------------------------------------------

    /// Achtundsechzig Mitglieder - gross genug, dass Listen blaettern und die Statistik
    /// etwas zu rechnen hat, klein genug, dass eine Vorfuehrung uebersichtlich bleibt.
    ///
    /// Die Mischung ist die eines echten Vereins und nicht gleichverteilt: die meisten
    /// aktiv, ein Fuenftel passiv, ein paar Ehrenmitglieder, einige ausgetreten. Ohne
    /// diese Mischung zeigen die Vorauswahl-Schalter auf `/mitglieder` ueberall dieselbe
    /// Zahl, und die Statistik haette keine Altersstruktur.
    private async Task LegeMitgliederAn(CancellationToken abbruch)
    {
        var namen = ErzeugeNamen(68);

        for (var i = 0; i < namen.Count; i++)
        {
            var (vorname, nachname, weiblich) = namen[i];

            // Die Statusverteilung: 46 aktiv, 13 passiv, 4 Ehrenmitglieder, 5 ausgetreten.
            var status = i switch
            {
                < 46 => "aktiv",
                < 59 => "passiv",
                < 63 => "Ehrenmitglied",
                _ => "ausgetreten",
            };

            // Alter: Jugendliche in der Anfaengerprobe, der Rest breit gestreut bis 72.
            var alter = i < 12 ? zufall.Next(9, 17) : zufall.Next(18, 73);
            var geburt = Heute.AddYears(-alter).AddDays(zufall.Next(0, 360));
            // Eintritt: nie vor dem zehnten Geburtstag und nie in der Zukunft.
            var fruehester = geburt.AddYears(10);
            var eintritt = fruehester > Heute ? Heute : fruehester.AddDays(zufall.Next(0, Math.Max(1, (Heute - fruehester).Days)));

            var mitglied = new Mitglied
            {
                Vorname = vorname,
                Nachname = nachname,
                Mitgliedsnummer = $"{1000 + i}",
                MitgliedsstatusId = Wert("mitgliedsstatus", status),
                AnredeId = Wert("anreden", weiblich ? "Frau" : "Herr"),
                GeschlechtId = Wert("geschlecht", weiblich ? "weiblich" : "männlich"),
                Strasse = $"{Erfundeneswelt.Strassen[zufall.Next(Erfundeneswelt.Strassen.Length)]} {zufall.Next(1, 60)}",
                Plz = Erfundeneswelt.Plz,
                Ort = Erfundeneswelt.Ort,
                Telefon = $"01234 {zufall.Next(100000, 999999)}",
                Email = $"{Kleinbuchstaben(vorname)}.{Kleinbuchstaben(nachname)}@example.org",
                Geburtsdatum = DateTime.SpecifyKind(geburt, DateTimeKind.Utc),
                Eintrittsdatum = DateTime.SpecifyKind(eintritt, DateTimeKind.Utc),
                Austrittsdatum = status == "ausgetreten"
                    ? DateTime.SpecifyKind(Heute.AddDays(-zufall.Next(30, 900)), DateTimeKind.Utc)
                    : null,
                NimmtAnSpielterminenTeil = status is "aktiv",
                JackengroesseId = Wert("jackengroessen", Groesse(alter, weiblich)),
                HosengroesseId = Wert("hosengroessen", Groesse(alter, weiblich)),
            };

            // Register nur fuer die, die auch spielen.
            if (status is "aktiv" or "Ehrenmitglied")
                mitglied.RegisterId = Wert("register-stimmlagen", RegisterFuer(i));

            db.Mitglieder.Add(mitglied);
            mitglieder.Add(mitglied);
        }

        SetzeJubilaeumsEintritte();
        await db.SaveChangesAsync(abbruch);
        await VerknuepfeDasDemokontoMitEinemMitglied(abbruch);
        await LegeAemterAn(abbruch);
        await LegeInstrumentenzuordnungenAn(abbruch);
        await LegeProbenzuordnungenAn(abbruch);
    }

    /// Legt fuer einige aktive Mitglieder den Eintritt so, dass die Jubilaeenliste etwas zeigt.
    ///
    /// Zufaellig verteilte Eintrittsdaten ergeben nur selten genau fuenf, zehn, fuenfundzwanzig
    /// oder fuenfzig Jahre - die Seite zeigte dann in der Vorfuehrung eine leere Liste. Gesetzt
    /// werden Jubilaen im laufenden und im naechsten Jahr; ein Mitglied kommt dafuer nur in
    /// Frage, wenn es beim Eintritt mindestens zehn Jahre alt war.
    private void SetzeJubilaeumsEintritte()
    {
        var aktiv = Wert("mitgliedsstatus", "aktiv");
        var erwachsene = mitglieder.Select((m, i) => (m, i)).Where(x => x.i >= 12 && x.m.MitgliedsstatusId == aktiv).Select(x => x.m).ToList();
        var ziele = new (int Jahre, int Folgejahr)[] { (5, 0), (10, 0), (25, 0), (50, 0), (5, 1), (10, 1), (25, 1) };
        var vergeben = new HashSet<Mitglied>();

        foreach (var (jahre, folgejahr) in ziele)
        {
            var jahr = Heute.Year + folgejahr - jahre;
            var eintritt = new DateTime(jahr, zufall.Next(1, 13), zufall.Next(1, 28), 0, 0, 0, DateTimeKind.Utc);
            var kandidat = erwachsene.FirstOrDefault(m => !vergeben.Contains(m) && m.Geburtsdatum!.Value.AddYears(10) <= eintritt);
            if (kandidat is null) continue;
            kandidat.Eintrittsdatum = eintritt;
            vergeben.Add(kandidat);
        }
    }

    /// Haengt das Demokonto an ein Mitglied.
    ///
    /// **Ohne das ist der ganze Mitgliederbereich nicht vorfuehrbar**: `/mein/termine`,
    /// `/mein/proben`, das eigene Profil und das Postfach zeigen dann nur "Zu diesem Konto
    /// ist kein Mitglied verknüpft" - und das ist eines der Hauptmodule. Beim ersten
    /// Bildlauf fuer die Broschuere stand genau dieser Satz im Bild.
    ///
    /// Gewaehlt wird das erste aktive Mitglied: Es traegt ein Amt, spielt ein Instrument,
    /// ist einer Probenreihe zugeordnet und hat Zusagen - im Mitgliederbereich ist also
    /// ueberall etwas zu sehen.
    private async Task VerknuepfeDasDemokontoMitEinemMitglied(CancellationToken abbruch)
    {
        var konto = await db.Users.OrderBy(u => u.Id).FirstOrDefaultAsync(abbruch);
        if (konto is null) return;

        var mitglied = mitglieder.First(m => m.MitgliedsstatusId == Wert("mitgliedsstatus", "aktiv"));
        mitglied.UserId = konto.Id;
        await db.SaveChangesAsync(abbruch);
    }

    /// Die ersten acht aktiven Mitglieder tragen je ein Amt - der Vorstand. "Ausbilder"
    /// bekommen drei, denn die Statistik rechnet die Ausbilderverguetung ueber dieses Amt.
    private async Task LegeAemterAn(CancellationToken abbruch)
    {
        var aktive = mitglieder.Where(m => m.MitgliedsstatusId == Wert("mitgliedsstatus", "aktiv")).ToList();

        for (var i = 0; i < Erfundeneswelt.Aemter.Length && i < aktive.Count; i++)
            db.MitgliedAemter.Add(new MitgliedAmt { MitgliedId = aktive[i].Id, AmtId = Wert("aemter", Erfundeneswelt.Aemter[i]) });

        foreach (var m in aktive.Skip(Erfundeneswelt.Aemter.Length).Take(2))
            db.MitgliedAemter.Add(new MitgliedAmt { MitgliedId = m.Id, AmtId = Wert("aemter", "Ausbilder") });

        await db.SaveChangesAsync(abbruch);
    }

    /// Wer spielt was. Das Register bestimmt das Instrument - ein Trommler bekommt keine
    /// Boehmfloete -, und wer Konzert spielt, spielt es auf demselben Instrument.
    private async Task LegeInstrumentenzuordnungenAn(CancellationToken abbruch)
    {
        var marsch = Wert("vortragsarten", "Marsch");
        var konzert = Wert("vortragsarten", "Konzert");
        var spieler = mitglieder.Where(m => m.RegisterId is not null).ToList();

        // Reihum ueber die Pulte statt gewuerfelt. Gewuerfelt sah beim ersten Lauf so aus:
        // "Böhmflöte, 2. Stimme - 4 gefordert, 0 zugeordnet". Das ist keine Unterbesetzung,
        // das sieht nach kaputten Daten aus. In einem Zug ist die 1. Stimme am staerksten
        // besetzt, die 3. am schwaechsten - `Pulte` bildet das ab, und die
        // Besetzungsuebersicht der Demo zeigt danach echte Zahlen mit einzelnen Luecken.
        var naechstesPult = new Dictionary<string, int>();

        foreach (var m in spieler)
        {
            var register = werte.Single(w => w.Value.Id == m.RegisterId!.Value).Key.Split('/')[1];
            var pulte = Pulte(register);
            var i = naechstesPult.TryGetValue(register, out var n) ? n : 0;
            naechstesPult[register] = i + 1;

            var (instrument, stimme) = pulte[i % pulte.Count];
            var typ = instrumententypen.Single(t => t.Wert == instrument);

            db.Instrumentenzuordnungen.Add(new Instrumentenzuordnung
            {
                MitgliedId = m.Id, InstrumententypId = typ.Id, VortragsartId = marsch, Stimme = stimme,
            });

            // Etwa die Haelfte der Melodiespieler spielt auch im Konzert mit.
            if (instrument is "Böhmflöte" or "Piccoloflöte" or "Lyra" or "Marschtrommel" && zufall.Next(2) == 0)
                db.Instrumentenzuordnungen.Add(new Instrumentenzuordnung
                {
                    MitgliedId = m.Id, InstrumententypId = typ.Id, VortragsartId = konzert, Stimme = stimme,
                });
        }

        await db.SaveChangesAsync(abbruch);
    }

    private async Task LegeProbenzuordnungenAn(CancellationToken abbruch)
    {
        var haupt = probenreihen[0];
        var anfaenger = probenreihen[1];
        var register = probenreihen[2];

        foreach (var m in mitglieder.Where(m => m.RegisterId is not null))
        {
            var jung = m.Geburtsdatum is { } g && (Heute - g).TotalDays / 365.25 < 17;
            db.MitgliedProbenreihen.Add(new MitgliedProbenreihe { MitgliedId = m.Id, ProbenreiheId = jung ? anfaenger.Id : haupt.Id });

            // Die Trommler haben zusaetzlich ihre Registerprobe - und ein paar Ausbilder
            // sind in beiden Reihen, genau der Fall, fuer den es die n:m-Zuordnung gibt.
            if (m.RegisterId == Wert("register-stimmlagen", "Trommel"))
                db.MitgliedProbenreihen.Add(new MitgliedProbenreihe { MitgliedId = m.Id, ProbenreiheId = register.Id });
        }

        await db.SaveChangesAsync(abbruch);
    }

    // --- Hilfsmittel -----------------------------------------------------------

    /// Eindeutige Namenspaare. Bei 68 Mitgliedern aus 40 Vornamen und 30 Nachnamen kommen
    /// Wiederholungen vor - erlaubt sind sie, solange die KOMBINATION eindeutig bleibt;
    /// zwei "Lars Kruse" in einer Vorfuehrung waeren verwirrend.
    private List<(string Vorname, string Nachname, bool Weiblich)> ErzeugeNamen(int anzahl)
    {
        var gesehen = new HashSet<string>();
        var liste = new List<(string, string, bool)>();

        while (liste.Count < anzahl)
        {
            var weiblich = zufall.Next(2) == 0;
            var vorname = weiblich
                ? Erfundeneswelt.VornamenWeiblich[zufall.Next(Erfundeneswelt.VornamenWeiblich.Length)]
                : Erfundeneswelt.VornamenMaennlich[zufall.Next(Erfundeneswelt.VornamenMaennlich.Length)];
            var nachname = Erfundeneswelt.Nachnamen[zufall.Next(Erfundeneswelt.Nachnamen.Length)];
            if (gesehen.Add($"{vorname} {nachname}")) liste.Add((vorname, nachname, weiblich));
        }

        return liste;
    }

    /// Die Registerverteilung eines Spielmannszugs: viele Pfeifen, viele Trommeln, ein
    /// paar Fanfaren, eine Lyra. Fest nach Reihenfolge statt gewuerfelt, damit die
    /// Besetzungsuebersicht eines Termins verlaesslich Zahlen zeigt.
    private static string RegisterFuer(int i) => (i % 10) switch
    {
        0 or 1 or 2 or 3 => "Pfeife",
        4 or 5 or 6 => "Trommel",
        7 or 8 => "Fanfare",
        _ => "Lyra",
    };

    /// Die Pulte eines Registers in der Reihenfolge, in der sie besetzt werden.
    ///
    /// Die Haeufigkeit steckt in der Wiederholung: Wer reihum verteilt, besetzt die
    /// 1. Stimme dreimal so oft wie die 3. Die Reihenfolge deckt sich mit der
    /// Mindestbesetzung der Terminarten - so kommen in der Demo Zeilen heraus, die erfuellt
    /// sind, und einzelne, die es knapp nicht sind. Beides soll man sehen.
    private static List<(string Instrument, int Stimme)> Pulte(string register) => register switch
    {
        "Pfeife" =>
        [
            ("Böhmflöte", 1), ("Böhmflöte", 1), ("Böhmflöte", 2), ("Piccoloflöte", 1),
            ("Böhmflöte", 1), ("Böhmflöte", 2), ("Böhmflöte", 3), ("Piccoloflöte", 2),
            ("Böhmflöte", 1), ("Böhmflöte", 2), ("Böhmflöte", 1), ("Piccoloflöte", 1),
        ],
        "Trommel" =>
        [
            ("Marschtrommel", 1), ("Marschtrommel", 1), ("Marschtrommel", 2),
            ("Große Trommel", 1), ("Marschtrommel", 1), ("Becken", 1),
            ("Marschtrommel", 2), ("Landsknechttrommel", 1), ("Marschtrommel", 1),
        ],
        "Fanfare" => [("Naturfanfare", 1), ("Naturfanfare", 1), ("Naturfanfare", 2)],
        _ => [("Lyra", 1)],
    };

    private static string Groesse(int alter, bool weiblich) => alter switch
    {
        < 11 => "Kinder 140",
        < 13 => "Kinder 152",
        < 16 => "Kinder 164",
        _ => weiblich ? "Damen 40" : "Herren 50",
    };

    private static string Kleinbuchstaben(string text) => text.ToLowerInvariant()
        .Replace("ä", "ae").Replace("ö", "oe").Replace("ü", "ue").Replace("ß", "ss");
}
