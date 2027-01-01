using Fortissimo.Data;
using Fortissimo.Demodaten;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

// Erzeugt einen erfundenen Vereinsbestand fuer ein Demosystem.
//
//   DATABASE_URL=… dotnet run --project src/Fortissimo.Demodaten
//   DATABASE_URL=… dotnet run --project src/Fortissimo.Demodaten -- --ersetzen
//   DATABASE_URL=… dotnet run --project src/Fortissimo.Demodaten -- --nur-wenn-leer
//   DATABASE_URL=… dotnet run --project src/Fortissimo.Demodaten -- --zuruecksetzen [--alle 2]
//
// Ohne `--ersetzen` laeuft das Werkzeug nur gegen eine LEERE Datenbank. Das ist kein
// Gaengelband, sondern der Schutz davor, einen echten Bestand mit erfundenen Mitgliedern
// zu vermischen - hinterher liesse sich beides nicht mehr auseinanderhalten.

var ersetzen = args.Contains("--ersetzen");

// Fuer den Demo-Stack: Beim ersten Hochfahren wird erzeugt, bei jedem weiteren nicht mehr -
// und zwar ohne Fehler. Ohne diesen Schalter scheiterte der Dienst beim zweiten
// `docker compose up` an der nicht mehr leeren Datenbank, und mit ihm der ganze Stack
// (das Backend wartet auf `service_completed_successfully`).
var nurWennLeer = args.Contains("--nur-wenn-leer");

// `--zuruecksetzen` leert ALLES und baut den Demobestand neu auf; `--alle <stunden>` macht
// daraus einen Dauerdienst. Das braucht ein oeffentliches Demosystem: Seine Zugangsdaten
// stehen in der Broschuere, und wer sich anmeldet, kann alles aendern - auch das Passwort,
// mit dem der naechste Besucher hineinwollte (Nutzer am 2026-09-18).
//
// NICHT dasselbe wie `--ersetzen`: Das hebt nur den Schutz gegen eine belegte Datenbank
// auf und wuerde den Bestand VERDOPPELN.
var zuruecksetzen = args.Contains("--zuruecksetzen");
var alleStunden = LiesStunden(args);

using var abbruchQuelle = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; abbruchQuelle.Cancel(); };

var verbindung = Environment.GetEnvironmentVariable("DATABASE_URL");
if (string.IsNullOrWhiteSpace(verbindung))
{
    Console.Error.WriteLine("DATABASE_URL ist nicht gesetzt - in welche Datenbank soll der Demobestand?");
    return 1;
}

await using var anbieter = new ServiceCollection()
    .AddFortissimoDbContext(DatenbankUrl.NachNpgsql(verbindung))
    .BuildServiceProvider();
await using var bereich = anbieter.CreateAsyncScope();
var db = bereich.ServiceProvider.GetRequiredService<FortissimoDbContext>();

try
{
    // Schema und Struktur zuerst - das Werkzeug soll gegen eine frisch angelegte, leere
    // Datenbank laufen koennen, ohne dass vorher jemand die Anwendung dagegen startet.
    // `DatenbankStart` ist derselbe Weg, den die API nimmt (auch fuer den Prisma-Altbestand),
    // und `Seed` legt die Stammdaten-KATEGORIEN an, deren Keys im Code stehen.
    Console.WriteLine("Datenbank vorbereiten …");
    var stand = await DatenbankStart.Vorbereiten(db, abbruchQuelle.Token);
    Console.WriteLine($"  {stand}");

    var adminEmail = Environment.GetEnvironmentVariable("SEED_ADMIN_EMAIL") ?? "admin@example.org";
    var adminPasswort = Environment.GetEnvironmentVariable("SEED_ADMIN_PASSWORD") ?? "demo-passwort-aendern";
    if (await Seed.Ausfuehren(db, adminEmail, adminPasswort, abbruchQuelle.Token))
        Console.WriteLine($"  Administrator angelegt: {adminEmail}");

    if (zuruecksetzen)
    {
        var lauf = 0;
        while (true)
        {
            // Als Dauerdienst wird ZUERST gewartet. Beim Hochfahren des Stacks hat der
            // Dienst `demodaten` den Bestand gerade erst angelegt; sofort zurueckzusetzen
            // waere reine Doppelarbeit. Der Preis: Nach einem Neustart des Containers
            // dauert es wieder die volle Frist - unkritisch, denn ein Neustart aendert am
            // Bestand nichts.
            if (alleStunden is { } wartezeit)
            {
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Nächstes Zurücksetzen in {wartezeit} Stunden.");
                await Task.Delay(TimeSpan.FromHours(wartezeit), abbruchQuelle.Token);
            }

            await Ruecksetzung.Fuehre(db, DatenbankUrl.NachNpgsql(verbindung), adminEmail, adminPasswort, abbruchQuelle.Token);
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Demobestand zurückgesetzt (Lauf {++lauf}).");

            if (alleStunden is null) return 0;

            // Ein frischer Kontext je Runde: Der alte haelt nach jedem TRUNCATE mehr
            // veraltete Eintraege, und ein Dienst, der wochenlang laeuft, soll nicht
            // langsam volllaufen.
            db.ChangeTracker.Clear();
        }
    }

    var mitglieder = await db.Mitglieder.CountAsync(abbruchQuelle.Token);
    var termine = await db.Termine.CountAsync(abbruchQuelle.Token);

    if ((mitglieder > 0 || termine > 0) && nurWennLeer)
    {
        Console.WriteLine($"Es steht schon ein Bestand in dieser Datenbank ({mitglieder} Mitglieder, "
            + $"{termine} Termine) - der Demobestand wird nicht noch einmal erzeugt.");
        return 0;
    }

    if ((mitglieder > 0 || termine > 0) && !ersetzen)
    {
        Console.Error.WriteLine($"""
            Diese Datenbank ist nicht leer ({mitglieder} Mitglieder, {termine} Termine).

            Der Demobestand gehört in ein leeres System: Erfundene Mitglieder neben echten
            lassen sich hinterher nicht mehr auseinanderhalten.

            Wenn der vorhandene Bestand wirklich weg soll, hilft das Altdaten-Werkzeug:
              dotnet run --project src/Fortissimo.Altdaten -- erstbefuellung …
            Oder eine frische Datenbank anlegen - Schema und Stammdaten legt dieses
            Werkzeug selbst an.

            --zuruecksetzen leert ALLES und baut den Demobestand neu auf; mit
            --alle <stunden> laeuft es als Dauerdienst weiter. Das ist der Schutz
            eines oeffentlichen Demosystems gegen Aenderungen seiner Besucher.
            """);
        return 1;
    }

    Console.WriteLine($"Erzeuge den Demobestand für „{Erfundeneswelt.Vereinsname}\" …\n");
    var bericht = await new Demobestand(db).Erzeuge(abbruchQuelle.Token);

    foreach (var (name, zahl) in bericht.Angelegt)
        Console.WriteLine($"  {name,-24} {zahl,7:N0}");

    Console.WriteLine($"""

        Fertig. Alle Namen, Orte und Stücke sind erfunden (siehe Erfundeneswelt.cs).

        Zum Anmelden: {adminEmail}
        """);
    return 0;
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("Abgebrochen.");
    return 130;
}


// Liest `--alle <stunden>`; ohne die Angabe laeuft das Zuruecksetzen genau einmal.
static double? LiesStunden(string[] args)
{
    var stelle = Array.IndexOf(args, "--alle");
    if (stelle < 0 || stelle + 1 >= args.Length) return null;
    return double.TryParse(args[stelle + 1], System.Globalization.CultureInfo.InvariantCulture, out var h) && h > 0
        ? h
        : throw new ArgumentException($"--alle braucht eine Stundenzahl größer als null, bekam \"{args[stelle + 1]}\".");
}
