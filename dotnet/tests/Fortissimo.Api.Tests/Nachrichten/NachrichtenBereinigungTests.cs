using Fortissimo.Api.Benachrichtigungen;
using Fortissimo.Api.Mail;
using Fortissimo.Api.Nachrichten;
using Fortissimo.Shared.Zeitplaene;
using Fortissimo.Api.Push;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fortissimo.Api.Tests.Nachrichten;

/// Deckt den Zeitplan-Job selbst ab (siehe nachrichten.service.ts: naechtlicheBereinigung).
/// Cron/Uhrzeit gegen Europe/Berlin sind bereits generisch in ZeitplanTests geprueft
/// (siehe ZeitplanDienst.NaechsterLauf) - hier geht es nur um Name/Cron-String der
/// Registrierung und um das fachliche Protokollieren von Erfolg und Fehlschlag.
public class NachrichtenBereinigungTests
{
    private ServiceProvider sp = null!;
    private FortissimoDbContext db = null!;
    private ProtokollFake protokoll = null!;
    private NachrichtenBereinigung aufgabe = null!;

    private async Task Setup(string praefix)
    {
        var services = new ServiceCollection()
            .AddFortissimoDbContext(await Datenbanken.NeuLeer(praefix))
            .MitEntschaerfterEfWarnung();
        services.AddSingleton<IMailVersand>(new MailFake());
        services.AddSingleton<IPush>(new PushFake());
        services.AddSingleton(TestKonfiguration.Mit());
        services.AddSingleton<Microsoft.Extensions.Logging.ILogger<BenachrichtigungService>>(NullLogger<BenachrichtigungService>.Instance);
        services.AddScoped<BenachrichtigungService>();
        services.AddScoped<NachrichtenRepository>();

        sp = services.BuildServiceProvider();
        db = sp.GetRequiredService<FortissimoDbContext>();
        await db.Database.MigrateAsync();

        protokoll = new ProtokollFake();
        var service = new NachrichtenService(sp.GetRequiredService<NachrichtenRepository>(), protokoll, sp.GetRequiredService<IServiceScopeFactory>(), NullLogger<NachrichtenService>.Instance);
        aufgabe = new NachrichtenBereinigung(service, protokoll, NullLogger<NachrichtenBereinigung>.Instance);
    }

    [TearDown]
    public async Task Teardown()
    {
        db.Dispose();
        await sp.DisposeAsync();
    }

    [Test]
    public void Schluessel_und_Standardtakt_stehen_auf_die_naechtliche_Bereinigung()
    {
        Assert.That(NachrichtenBereinigung.Schluessel, Is.EqualTo("nachrichten-bereinigung"));
        Assert.That(NachrichtenBereinigung.StandardAktiv, Is.True);
        Assert.That(NachrichtenBereinigung.StandardTakt.ZuCron(), Is.EqualTo("30 3 * * *"));
    }

    [Test]
    public async Task Ausfuehren_protokolliert_die_Anzahl_geloeschter_Nachrichten()
    {
        await Setup("nachrichten-bereinigung-erfolg");
        db.Nachrichten.Add(new Nachricht { Betreff = "Alt", Text = "T", Kanaele = [NachrichtKanal.EMAIL], CreatedAt = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc) });
        await db.SaveChangesAsync();

        var ergebnis = await aufgabe.Ausfuehren(CancellationToken.None);

        Assert.That(ergebnis.Erfolg, Is.True);
        Assert.That(ergebnis.Meldung, Does.Contain("1 Nachrichten entfernt"));
        Assert.That(protokoll.Fehler, Is.Empty);
        Assert.That(protokoll.Infos, Has.Count.EqualTo(1));
        Assert.That(protokoll.Infos[0].Bereich, Is.EqualTo(ProtokollBereich.NACHRICHTEN));
        Assert.That(protokoll.Infos[0].Text, Does.Contain("1 Nachrichten entfernt"));
    }

    [Test]
    public async Task Ausfuehren_faengt_einen_Fehler_ab_statt_ihn_weiterzuwerfen()
    {
        await Setup("nachrichten-bereinigung-fehler");
        db.Dispose(); // erzwingt eine Ausnahme beim naechsten DB-Zugriff (ObjectDisposedException)

        Assert.DoesNotThrowAsync(() => aufgabe.Ausfuehren(CancellationToken.None));
    }

    [Test]
    public async Task Ausfuehren_protokolliert_einen_Fehlschlag_fachlich()
    {
        await Setup("nachrichten-bereinigung-fehler-protokoll");
        db.Dispose();

        var ergebnis = await aufgabe.Ausfuehren(CancellationToken.None);

        Assert.That(ergebnis.Erfolg, Is.False, "die Jobliste soll den Fehlschlag zeigen");
        Assert.That(protokoll.Infos, Is.Empty);
        Assert.That(protokoll.Fehler, Has.Count.EqualTo(1));
        Assert.That(protokoll.Fehler[0].Bereich, Is.EqualTo(ProtokollBereich.NACHRICHTEN));
        Assert.That(protokoll.Fehler[0].Text, Does.Contain("nächtliche Nachrichten-Bereinigung ist abgebrochen"));
    }
}
