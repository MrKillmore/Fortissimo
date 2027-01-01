using Fortissimo.Data.Entitaeten;
using Fortissimo.Api.Common;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Api.Zeitplan;
using Fortissimo.Data;
using Fortissimo.Shared.Zeitplaene;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fortissimo.Api.Tests.Zeitplan;

/// <summary>
/// Prüft Liste, Änderung und sofortiges Ausführen der Läufe gegen eine echte Datenbank.
/// </summary>
public class ZeitplanServiceTests
{
    private static readonly DateTime Jetzt = new(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);

    private Testdatenbank datenbank = null!;
    private ServiceProvider provider = null!;
    private FortissimoDbContext db = null!;
    private ZeitplanSignal signal = null!;
    private ZeitplanLaeufer laeufer = null!;
    private ZeitplanService service = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup()
    {
        datenbank = await Testdatenbank.Anlegen("zeitplan-service", mitSeed: false);
        provider = new ServiceCollection()
            .AddFortissimoDbContext(datenbank.Verbindung).MitEntschaerfterEfWarnung()
            .AddScoped<TestAufgabe>().BuildServiceProvider();
    }

    [OneTimeTearDown]
    public void EinmalTeardown()
    {
        provider.Dispose();
        datenbank.Dispose();
    }

    [SetUp]
    public async Task Setup()
    {
        TestAufgabe.Zuruecksetzen();
        db = await datenbank.Zuruecksetzen();
        signal = new ZeitplanSignal();
        var registrierung = ZeitplanRegistrierung.Von<TestAufgabe>();
        laeufer = new ZeitplanLaeufer(provider.GetRequiredService<IServiceScopeFactory>(), [registrierung], NullLogger<ZeitplanLaeufer>.Instance);
        service = new ZeitplanService(db, [registrierung], signal, laeufer);
    }

    /// <summary>Ohne Einstellung zeigt die Liste die Vorgabe aus dem Code und den nächsten Lauf.</summary>
    [Test]
    public async Task Die_Liste_zeigt_ohne_Einstellung_die_Vorgabe()
    {
        var liste = await service.Liste(Jetzt);

        var eintrag = liste.Single();
        Assert.That(eintrag.Schluessel, Is.EqualTo("test-lauf"));
        Assert.That(eintrag.Bezeichnung, Is.EqualTo("Testlauf"));
        Assert.That(eintrag.Aktiv, Is.True);
        Assert.That(eintrag.IstStandard, Is.True);
        Assert.That(eintrag.Satz, Is.EqualTo("Jeden Tag um 7:00 Uhr"));
        Assert.That(eintrag.NaechsterLauf, Is.EqualTo(new DateTime(2026, 11, 2, 6, 0, 0, DateTimeKind.Utc)), "07:00 Berlin im Winter = 06:00 UTC");
        Assert.That(eintrag.LetzterLauf, Is.Null);
    }

    /// <summary>Eine Änderung gilt sofort, wird gespeichert und weckt den Zeitplan-Dienst.</summary>
    [Test]
    public async Task Speichern_aendert_den_wirksamen_Stand_und_weckt_den_Dienst()
    {
        var aenderung = signal.Aenderung;

        var neu = await service.Speichere("test-lauf",
            new UpdateZeitplanDto(false, Takt.AnWochentagen(Wochentage.MONTAG | Wochentage.DONNERSTAG, new TimeOnly(18, 30))), Jetzt);

        Assert.That(neu.Aktiv, Is.False);
        Assert.That(neu.IstStandard, Is.False);
        Assert.That(neu.Satz, Is.EqualTo("Montags und donnerstags um 18:30 Uhr"));
        Assert.That(neu.NaechsterLauf, Is.Null, "ausgeschaltet: kein nächster Lauf");
        Assert.That(aenderung.IsCompleted, Is.True, "der Dienst muss geweckt werden");

        var (aktiv, takt) = await service.Wirksam("test-lauf");
        Assert.That(aktiv, Is.False);
        Assert.That(takt.Haeufigkeit, Is.EqualTo(Haeufigkeit.WOCHENTAGE));
        Assert.That(takt.Uhrzeit, Is.EqualTo(new TimeOnly(18, 30)));
    }

    /// <summary>Wer die Vorgabe wieder einstellt, löscht die Überschreibung: eine spätere Änderung der Vorgabe wirkt dann wieder.</summary>
    [Test]
    public async Task Speichern_mit_den_Vorgabewerten_loescht_die_Ueberschreibung()
    {
        await service.Speichere("test-lauf", new UpdateZeitplanDto(false, Takt.Monatlich(5, new TimeOnly(6, 0))), Jetzt);

        var zurueck = await service.Speichere("test-lauf", new UpdateZeitplanDto(true, TestAufgabe.StandardTakt), Jetzt);

        Assert.That(zurueck.IstStandard, Is.True);
        var zeile = await db.Zeitplaneinstellungen.AsNoTracking().SingleAsync();
        Assert.That(zeile.Aktiv, Is.Null);
        Assert.That(zeile.Haeufigkeit, Is.Null);
        Assert.That(zeile.Uhrzeit, Is.Null);
    }

    /// <summary>Unwichtige Angaben (Wochentage bei „täglich“) zählen nicht als Abweichung von der Vorgabe.</summary>
    [Test]
    public async Task Unwichtige_Angaben_machen_keine_Abweichung()
    {
        var takt = new Takt(Haeufigkeit.TAEGLICH, new TimeOnly(7, 0), Wochentage.MONTAG, 17, 6);

        var neu = await service.Speichere("test-lauf", new UpdateZeitplanDto(true, takt), Jetzt);

        Assert.That(neu.IstStandard, Is.True);
    }

    /// <summary>Review Focus 3: Ungültiges wird mit 400 abgelehnt und nicht gespeichert.</summary>
    [Test]
    public async Task Ein_ungueltiger_Takt_wird_mit_400_abgelehnt()
    {
        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Speichere("test-lauf",
            new UpdateZeitplanDto(true, Takt.AnWochentagen(Wochentage.KEIN, new TimeOnly(7, 0))), Jetzt));

        Assert.That(fehler!.StatusCode, Is.EqualTo(400));
        Assert.That(await db.Zeitplaneinstellungen.CountAsync(), Is.EqualTo(0));
    }

    /// <summary>Ein unbekannter Schlüssel ergibt 404.</summary>
    [Test]
    public void Ein_unbekannter_Schluessel_liefert_404()
    {
        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Speichere("gibt-es-nicht",
            new UpdateZeitplanDto(true, Takt.Taeglich(new TimeOnly(7, 0))), Jetzt));
        Assert.That(fehler!.StatusCode, Is.EqualTo(404));

        var ausfuehren = Assert.ThrowsAsync<HttpFehler>(() => service.FuehreAus("gibt-es-nicht", CancellationToken.None));
        Assert.That(ausfuehren!.StatusCode, Is.EqualTo(404));
    }

    /// <summary>„Jetzt ausführen“ geht auch bei ausgeschaltetem Lauf und trägt das Ergebnis ein.</summary>
    [Test]
    public async Task Jetzt_ausfuehren_geht_auch_bei_ausgeschaltetem_Lauf()
    {
        await service.Speichere("test-lauf", new UpdateZeitplanDto(false, TestAufgabe.StandardTakt), Jetzt);

        var ergebnis = await service.FuehreAus("test-lauf", CancellationToken.None);

        Assert.That(ergebnis.Erfolg, Is.True);
        Assert.That(TestAufgabe.Laeufe, Is.EqualTo(1));
        var liste = await service.Liste(Jetzt);
        Assert.That(liste.Single().LetzterLaufErfolgreich, Is.True);
        Assert.That(liste.Single().LetzteMeldung, Is.EqualTo("fertig"));
    }

    /// <summary>Review Focus 4: Läuft der Lauf gerade, antwortet „Jetzt ausführen“ mit 409.</summary>
    [Test]
    public async Task Jetzt_ausfuehren_waehrend_eines_Laufs_liefert_409()
    {
        TestAufgabe.Haelt = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var erster = laeufer.Laufen("test-lauf", CancellationToken.None);
        while (!laeufer.Laeuft("test-lauf")) await Task.Delay(10);

        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.FuehreAus("test-lauf", CancellationToken.None));
        Assert.That(fehler!.StatusCode, Is.EqualTo(409));
        Assert.That((await service.Liste(Jetzt)).Single().Laeuft, Is.True);

        TestAufgabe.Haelt.SetResult();
        await erster;
    }

    private static ZeitplanOptionWertDto[] Optionen(int zahl, int schalter = 1) =>
        [new("zahl", zahl), new("schalter", schalter)];

    /// <summary>Die Liste nennt alle Optionen des Laufs mit ihrer Vorgabe als wirksamem Wert.</summary>
    [Test]
    public async Task Liste_enthaelt_die_Optionen_mit_Vorgabe()
    {
        var optionen = (await service.Liste(Jetzt)).Single().Optionen;

        Assert.That(optionen.Select(o => (o.Option.Schluessel, o.Wert, o.IstStandard)),
            Is.EqualTo(new[] { ("zahl", 5, true), ("schalter", 1, true) }));
    }

    /// <summary>Gespeichert wird nur, was von der Vorgabe abweicht.</summary>
    [Test]
    public async Task Speichern_legt_nur_Abweichungen_ab()
    {
        var ergebnis = await service.Speichere("test-lauf", new UpdateZeitplanDto(true, TestAufgabe.StandardTakt, Optionen(7)), Jetzt);

        var zeilen = await db.Zeitplanoptionen.AsNoTracking().ToListAsync();
        Assert.That(zeilen.Select(z => (z.Lauf, z.Option, z.Wert)), Is.EqualTo(new[] { ("test-lauf", "zahl", 7) }));
        var zahl = ergebnis.Optionen.Single(o => o.Option.Schluessel == "zahl");
        Assert.That((zahl.Wert, zahl.IstStandard), Is.EqualTo((7, false)));
    }

    /// <summary>Wer die Vorgabe wieder einstellt, löscht die Überschreibung.</summary>
    [Test]
    public async Task Wert_gleich_Vorgabe_loescht_die_Zeile()
    {
        await service.Speichere("test-lauf", new UpdateZeitplanDto(true, TestAufgabe.StandardTakt, Optionen(7, 0)), Jetzt);
        Assert.That(await db.Zeitplanoptionen.CountAsync(), Is.EqualTo(2));

        await service.Speichere("test-lauf", new UpdateZeitplanDto(true, TestAufgabe.StandardTakt, Optionen(5, 1)), Jetzt);

        Assert.That(await db.Zeitplanoptionen.CountAsync(), Is.Zero);
    }

    /// <summary>Ohne Angabe von Optionen bleiben die gespeicherten Werte, wie sie sind.</summary>
    [Test]
    public async Task Optionen_null_laesst_Zeilen_unangetastet()
    {
        await service.Speichere("test-lauf", new UpdateZeitplanDto(true, TestAufgabe.StandardTakt, Optionen(7)), Jetzt);

        await service.Speichere("test-lauf", new UpdateZeitplanDto(false, TestAufgabe.StandardTakt), Jetzt);

        var zeile = await db.Zeitplanoptionen.AsNoTracking().SingleAsync();
        Assert.That((zeile.Option, zeile.Wert), Is.EqualTo(("zahl", 7)));
    }

    /// <summary>Ein Wert außerhalb des Bereichs wird mit 400 abgewiesen, und es wird nichts gespeichert.</summary>
    [Test]
    public async Task Ungueltiger_Wert_wird_mit_400_abgewiesen_und_nichts_gespeichert()
    {
        var fehler = Assert.ThrowsAsync<HttpFehler>(() =>
            service.Speichere("test-lauf", new UpdateZeitplanDto(false, Takt.AlleStunden(6), Optionen(11)), Jetzt));

        Assert.That(fehler!.StatusCode, Is.EqualTo(400));
        Assert.That(fehler.Message, Does.Contain("Eine Zahl"));
        Assert.That(await db.Zeitplanoptionen.CountAsync(), Is.Zero);
        Assert.That(await db.Zeitplaneinstellungen.CountAsync(), Is.Zero);
    }

    /// <summary>Eine gespeicherte Option, die der Lauf nicht mehr kennt, sperrt weder das Speichern noch zählt sie als Abweichung.</summary>
    [Test]
    public async Task Verwaiste_Optionszeile_sperrt_das_Speichern_nicht_und_wird_entfernt()
    {
        db.Zeitplanoptionen.Add(new Zeitplanoption { Lauf = "test-lauf", Option = "gibtEsNichtMehr", Wert = 5 });
        await db.SaveChangesAsync();

        Assert.That((await service.Liste(Jetzt)).Single(a => a.Schluessel == "test-lauf").IstStandard, Is.True);

        await service.Speichere("test-lauf", new UpdateZeitplanDto(true, TestAufgabe.StandardTakt, Optionen(7)), Jetzt);

        var zeilen = await db.Zeitplanoptionen.AsNoTracking().ToListAsync();
        Assert.That(zeilen.Select(z => z.Option), Is.EquivalentTo(new[] { "zahl" }));
    }

    /// <summary>Eine unbekannte Option wird mit 400 abgewiesen.</summary>
    [Test]
    public void Unbekannte_Option_wird_abgewiesen()
    {
        var fehler = Assert.ThrowsAsync<HttpFehler>(() =>
            service.Speichere("test-lauf", new UpdateZeitplanDto(true, TestAufgabe.StandardTakt, [new("gibtEsNicht", 1)]), Jetzt));

        Assert.That(fehler!.StatusCode, Is.EqualTo(400));
    }

    /// <summary>LaufOptionen liefert die Vorgabe, überlagert von dem, was gespeichert ist.</summary>
    [Test]
    public async Task LaufOptionen_liefert_Vorgabe_und_Ueberschreibung()
    {
        var optionen = new LaufOptionen(db);
        Assert.That(await optionen.Werte<TestAufgabe>(), Is.EquivalentTo(new Dictionary<string, int> { ["zahl"] = 5, ["schalter"] = 1 }));

        await service.Speichere("test-lauf", new UpdateZeitplanDto(true, TestAufgabe.StandardTakt, Optionen(7, 0)), Jetzt);

        Assert.That(await optionen.Werte<TestAufgabe>(), Is.EquivalentTo(new Dictionary<string, int> { ["zahl"] = 7, ["schalter"] = 0 }));
    }
}
