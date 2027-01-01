using Fortissimo.Api.Zeitplan;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fortissimo.Api.Tests.Zeitplan;

/// <summary>
/// Prüft, dass der Läufer Fehler abfängt, Ergebnisse festhält und gleichzeitige Läufe verhindert.
/// </summary>
/// <remarks>
/// Frühere Fassung dieser Prüfungen: ein werfender Lauf darf weder den Aufrufer mitreißen noch die
/// Schleife anhalten; ein Abbruch ist kein Fehler.
/// </remarks>
public class ZeitplanLaeuferTests
{
    /// <summary>Zählt Log-Aufrufe der Stufe Fehler, ohne echtes Logging zu betreiben.</summary>
    private sealed class LogSpion : ILogger<ZeitplanLaeufer>
    {
        public int FehlerAufrufe;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Error) Interlocked.Increment(ref FehlerAufrufe);
        }
    }

    private Testdatenbank datenbank = null!;
    private ServiceProvider provider = null!;
    private LogSpion log = null!;
    private ZeitplanLaeufer laeufer = null!;
    private FortissimoDbContext db = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup()
    {
        datenbank = await Testdatenbank.Anlegen("zeitplan-laeufer", mitSeed: false);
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
        log = new LogSpion();
        var registrierung = ZeitplanRegistrierung.Von<TestAufgabe>();
        laeufer = new ZeitplanLaeufer(provider.GetRequiredService<IServiceScopeFactory>(), [registrierung], log);
    }

    /// <summary>Ein werfender Lauf wird geloggt, als Fehler gemeldet und reißt den Aufrufer nicht mit; der nächste Lauf findet trotzdem statt.</summary>
    [Test]
    public async Task Ein_werfender_Lauf_wird_geloggt_und_der_naechste_findet_trotzdem_statt()
    {
        TestAufgabe.Wirft = new InvalidOperationException("kaputt");
        var ergebnis = await laeufer.Laufen(TestAufgabe.Schluessel, CancellationToken.None);

        Assert.That(ergebnis!.Erfolg, Is.False);
        Assert.That(ergebnis.Meldung, Is.EqualTo("kaputt"));
        Assert.That(log.FehlerAufrufe, Is.EqualTo(1), "der Fehler muss geloggt werden");

        TestAufgabe.Wirft = null;
        ergebnis = await laeufer.Laufen(TestAufgabe.Schluessel, CancellationToken.None);
        Assert.That(ergebnis!.Erfolg, Is.True);
        Assert.That(TestAufgabe.Laeufe, Is.EqualTo(2));
        Assert.That(log.FehlerAufrufe, Is.EqualTo(1), "kein weiterer Fehler-Log beim erfolgreichen Lauf");
    }

    /// <summary>Ein Abbruch ist kein Fehler und wird nicht geschluckt.</summary>
    [Test]
    public void Ein_Abbruch_wird_nicht_in_den_Fehlerpfad_geschluckt()
    {
        TestAufgabe.Wirft = new OperationCanceledException();

        Assert.ThrowsAsync<OperationCanceledException>(() => laeufer.Laufen(TestAufgabe.Schluessel, CancellationToken.None));
        Assert.That(log.FehlerAufrufe, Is.EqualTo(0));
    }

    /// <summary>Zeitpunkt, Erfolg und Meldung des letzten Laufs stehen danach in der Datenbank.</summary>
    [Test]
    public async Task Das_Ergebnis_wird_festgehalten()
    {
        TestAufgabe.Ergebnis = Fortissimo.Api.Zeitplan.LaufErgebnis.Ok("3 Mails verschickt");
        var vorher = DateTime.UtcNow.AddSeconds(-1);

        await laeufer.Laufen(TestAufgabe.Schluessel, CancellationToken.None);

        var zeile = await db.Zeitplaneinstellungen.AsNoTracking().SingleAsync(e => e.Schluessel == TestAufgabe.Schluessel);
        Assert.That(zeile.LetzterLaufErfolgreich, Is.True);
        Assert.That(zeile.LetzteMeldung, Is.EqualTo("3 Mails verschickt"));
        Assert.That(zeile.LetzterLauf, Is.GreaterThan(vorher));
        Assert.That(zeile.Aktiv, Is.Null, "das Festhalten des Ergebnisses überschreibt keine Einstellung");
        Assert.That(zeile.Haeufigkeit, Is.Null);
    }

    /// <summary>Review Focus 4: Läuft ein Lauf noch, startet ein zweiter nicht; danach geht es wieder.</summary>
    [Test]
    public async Task Ein_laufender_Lauf_wird_nicht_ein_zweites_Mal_gestartet()
    {
        TestAufgabe.Haelt = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var erster = laeufer.Laufen(TestAufgabe.Schluessel, CancellationToken.None);
        while (!laeufer.Laeuft(TestAufgabe.Schluessel)) await Task.Delay(10);

        var zweiter = await laeufer.Laufen(TestAufgabe.Schluessel, CancellationToken.None);

        Assert.That(zweiter, Is.Null, "zweiter Start während des ersten");
        Assert.That(TestAufgabe.Laeufe, Is.EqualTo(1));

        TestAufgabe.Haelt.SetResult();
        await erster;
        Assert.That(laeufer.Laeuft(TestAufgabe.Schluessel), Is.False);
        Assert.That(await laeufer.Laufen(TestAufgabe.Schluessel, CancellationToken.None), Is.Not.Null);
    }
}
