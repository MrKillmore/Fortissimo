using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Data;

/// Laeuft bei jedem Start und legt an, was eine Datenbank braucht, um bedienbar zu sein.
///
/// **Zwei Teile, und der Unterschied ist wesentlich:**
///
/// 1. **Struktur** - die Stammdaten-KATEGORIEN und die Dateikategorien aus
///    <see cref="Dateikategorien"/>, die der Code selbst vergibt. Ihre `key`s stehen fest im Code
///    (`"mitgliedsstatus"`, `"dateikategorien"`, `"vortragsarten"` …); ohne sie findet
///    keine Zuordnung ihr Ziel, und `Mitglied.mitgliedsstatusId` ist ein Pflichtfeld.
///    Diese Kategorien werden **immer** angelegt, idempotent.
/// 2. **Beispielwerte** - Anreden, Groessen, Terminarten, Probenreihen. Das sind
///    Vorschlaege fuer einen neuen Verein, keine Struktur.
///
/// **Die Beispielwerte kommen nur in eine fachlich leere Datenbank** (weder Mitglieder
/// noch Termine). Vorher liefen sie bei jedem Start und ergaenzten, was fehlte - mit der
/// Folge, dass geloeschte Beispieldaten beim naechsten Neustart wiederkamen. Nach einer
/// Erstbefuellung aus dem Altsystem waere genau das falsch: Der Nutzer hat am 2026-09-18
/// ausdruecklich "keine Seed-Daten" verlangt, und sieben Terminarten wie "Hochzeit" oder
/// "Firmenfeier" neben den siebzehn uebernommenen waeren nicht Erstbefuellung, sondern
/// Beimischung.
///
/// Die Pruefung braucht keinen Schalter in der `.env`, den jemand vergessen kann: Eine
/// Datenbank mit 105 Mitgliedern ist keine Neuinstallation, und das weiss sie selbst.
public static class Seed
{
    public const int BcryptRunden = 10;

    public static async Task<bool> Ausfuehren(FortissimoDbContext db, string adminEmail, string adminPasswort, CancellationToken ct)
    {
        var neu = false;
        if (!await db.Users.AnyAsync(u => u.Email == adminEmail, ct))
        {
            db.Users.Add(new User { Email = adminEmail, PasswordHash = BCrypt.Net.BCrypt.HashPassword(adminPasswort, BcryptRunden), Role = Role.ADMINISTRATOR });
            await db.SaveChangesAsync(ct);
            neu = true;
        }

        await LegeKategorienAn(db, ct);

        // Fachlich leer = Neuinstallation. Ein System mit uebernommenen Daten bekommt keine
        // Beispielwerte mehr dazu (Begruendung an der Klasse).
        var leer = !await db.Mitglieder.AnyAsync(ct) && !await db.Termine.AnyAsync(ct);
        if (!leer) return neu;

        await LegeBeispielwerteAn(db, ct);
        return neu;
    }

    /// Die Kategorien selbst - **Struktur**, ihre Keys stehen im Code. Immer, auch in einer
    /// vollen Datenbank: Eine fehlende Kategorie laesst Zuordnungen lautlos ins Leere
    /// laufen (`Uebernahme.Stammwert` meldet sie nur als Hinweis und laesst den Wert aus).
    private static async Task LegeKategorienAn(FortissimoDbContext db, CancellationToken ct)
    {
        foreach (var (key, label) in Kategorien)
            await Kategorie(db, key, label, key == DateikategorienKey ? BenoetigteDateikategorien : [], ct);
    }

    /// <summary>Represents the key of the category holding the file categories.</summary>
    private const string DateikategorienKey = "dateikategorien";

    /// <summary>Represents the file categories that must exist in every database.</summary>
    private static readonly string[] BenoetigteDateikategorien = [Dateikategorien.Dokument, Dateikategorien.Rechnung];

    /// Key und Anzeigename jeder Kategorie. Die Reihenfolge ist die der Stammdatenseite.
    private static readonly (string Key, string Label)[] Kategorien =
    [
        ("anreden", "Anreden"),
        ("geschlecht", "Geschlecht"),
        ("mitgliedsstatus", "Mitgliedsstatus"),
        ("register-stimmlagen", "Register/Stimmlagen"),
        ("aemter", "Ämter"),
        ("jackengroessen", "Jackengrößen"),
        ("hosengroessen", "Hosengrößen"),
        (DateikategorienKey, "Dateikategorien"),
        ("vortragsarten", "Vortragsarten"),
        ("notengattungen", "Notengattungen/Genres"),
        ("ausruestungstypen", "Ausrüstungstypen"),
    ];

    /// Vorschlaege fuer einen neuen Verein - nur in eine fachlich leere Datenbank.
    private static async Task LegeBeispielwerteAn(FortissimoDbContext db, CancellationToken ct)
    {
        await Kategorie(db, "anreden", "Anreden", ["Herr", "Frau", "Familie", "Dr."], ct);
        await Kategorie(db, "geschlecht", "Geschlecht", ["männlich", "weiblich", "divers", "keine Angabe"], ct);
        await Kategorie(db, "mitgliedsstatus", "Mitgliedsstatus", ["aktiv", "passiv", "Ehrenmitglied", "ausgetreten", "Kontakt/kein Mitglied"], ct);
        await Kategorie(db, "register-stimmlagen", "Register/Stimmlagen", ["Pfeife", "Trommel", "Fanfare", "Lyra"], ct);

        // Die Aemter des Vereins (seit dem 2026-09-15). "Ausbilder" steht hier nicht
        // zufaellig: In dieses Amt ist das fruehere Kennzeichen `Mitglied.istAusbilder`
        // aufgegangen, und die Ausbilderverguetung der Statistik erkennt es am Namen
        // (StatistikService.Ausbilderamt). Die Liste ist ein Vorschlag - jeder Verein pflegt
        // sie in den Stammdaten weiter, Registerfuehrer gibt es hier je Register des Seeds.
        await Kategorie(db, "aemter", "Ämter", [
            "Abteilungsleiter", "Stellvertretender Abteilungsleiter", "Kassenwart", "Schriftführer",
            "Jugendwart", "Ausbilder",
            "Registerführer Pfeife", "Registerführer Trommel", "Registerführer Fanfare", "Registerführer Lyra",
        ], ct);

        string[] kinder = ["128", "134", "140", "146", "152", "158", "164", "176"];
        string[] damen = ["32", "34", "36", "38", "40", "42", "44", "46", "48", "50", "52", "54"];
        string[] herren = ["44", "46", "48", "50", "52", "54", "56", "58", "60", "62", "64"];
        var groessen = kinder.Select(g => $"Kinder {g}").Concat(damen.Select(g => $"Damen {g}")).Concat(herren.Select(g => $"Herren {g}")).ToArray();
        await Kategorie(db, "jackengroessen", "Jackengrößen", groessen, ct);
        await Kategorie(db, "hosengroessen", "Hosengrößen", groessen, ct);

        await Probenreihe(db, "Hauptprobe", 0, ct);
        await Probenreihe(db, "Anfängerprobe", 1, ct);
        await Kategorie(db, DateikategorienKey, "Dateikategorien", [.. BenoetigteDateikategorien, "Klangbeispiel", "Foto"], ct);
        await Kategorie(db, "vortragsarten", "Vortragsarten", ["Marsch", "Konzert"], ct);
        await Kategorie(db, "notengattungen", "Notengattungen/Genres", ["Marsch", "Konzertstück", "Choral"], ct);
        await Kategorie(db, "ausruestungstypen", "Ausrüstungstypen", ["Regenjacke", "Uniformjacke", "Tragegestell", "Notenständer", "Notenhalter", "Instrument"], ct);
        await Terminart(db, "Hochzeit", 0, 60000, ct);
        await Terminart(db, "Firmenfeier", 1, 80000, ct);
        await Terminart(db, "Stadtfest", 2, null, ct);
        await Terminart(db, "Standkonzert", 3, null, ct);
        await Terminart(db, "Wettbewerb", 4, null, ct);
        await Terminart(db, "Grillfest", 5, null, ct);
        await Terminart(db, "Vereinsversammlung", 6, null, ct);
    }

    private static async Task Kategorie(FortissimoDbContext db, string key, string label, string[] werte, CancellationToken ct)
    {
        var kategorie = await db.StammdatenKategorien.Include(k => k.Werte).SingleOrDefaultAsync(k => k.Key == key, ct);
        if (kategorie is null) { kategorie = new StammdatenKategorie { Key = key, Label = label }; db.StammdatenKategorien.Add(kategorie); }
        for (var i = 0; i < werte.Length; i++)
            if (!kategorie.Werte.Any(w => w.Wert == werte[i]))
                kategorie.Werte.Add(new StammdatenWert { Wert = werte[i], Sortierung = i });
        await db.SaveChangesAsync(ct);
    }

    private static async Task Probenreihe(FortissimoDbContext db, string wert, int sortierung, CancellationToken ct)
    {
        if (!await db.Probenreihen.AnyAsync(p => p.Wert == wert, ct)) { db.Probenreihen.Add(new Probenreihe { Wert = wert, Sortierung = sortierung }); await db.SaveChangesAsync(ct); }
    }

    private static async Task Terminart(FortissimoDbContext db, string wert, int sortierung, int? preis, CancellationToken ct)
    {
        if (!await db.Terminarten.AnyAsync(t => t.Wert == wert, ct)) { db.Terminarten.Add(new Terminart { Wert = wert, Sortierung = sortierung, PreisvorschlagCent = preis }); await db.SaveChangesAsync(ct); }
    }
}
