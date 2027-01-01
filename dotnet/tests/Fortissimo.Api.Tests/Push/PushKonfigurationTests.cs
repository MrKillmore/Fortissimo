using Fortissimo.Api.Push;
using Fortissimo.Api.Tests.Infrastruktur;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Fortissimo.Api.Tests.Push;

public class PushKonfigurationTests
{
    /// Zaehlt Warnungs-Log-Aufrufe, ohne echtes Logging zu betreiben (gleiches Muster wie
    /// ZeitplanDienstTests.LogSpion/TokenDienstTests.LogSpion).
    private sealed class LogSpion : ILogger<PushKonfiguration>
    {
        public int WarnAufrufe;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        { if (logLevel == LogLevel.Warning) WarnAufrufe++; }
    }

    [Test]
    public void Ohne_Schluessel_warnt_die_Konstruktion_genau_einmal_und_bleibt_inaktiv()
    {
        var log = new LogSpion();
        var konfig = new PushKonfiguration(TestKonfiguration.Mit(("VAPID_PUBLIC_KEY", null), ("VAPID_PRIVATE_KEY", null)), log);
        Assert.That(log.WarnAufrufe, Is.EqualTo(1));
        Assert.That(konfig.IstAktiv, Is.False);
        Assert.That(konfig.OeffentlicherSchluessel, Is.Null);
    }

    [Test]
    public void Mit_Schluesseln_bleibt_die_Konstruktion_stumm_und_ist_aktiv()
    {
        var (pub, priv) = VapidTestSchluessel.ErzeugeSchluesselpaar();
        var log = new LogSpion();
        var konfig = new PushKonfiguration(TestKonfiguration.Mit(("VAPID_PUBLIC_KEY", pub), ("VAPID_PRIVATE_KEY", priv)), log);
        Assert.That(log.WarnAufrufe, Is.Zero);
        Assert.That(konfig.IstAktiv, Is.True);
        Assert.That(konfig.OeffentlicherSchluessel, Is.EqualTo(pub));
        Assert.That(konfig.Authentifizierung, Is.Not.Null);
    }

    /// Kernaussage des Fixes (Review-Punkt 4): als Singleton registriert, konstruiert der
    /// ServiceProvider `PushKonfiguration` nur einmal, egal wie oft `IPush`/`PushDienst`
    /// (transient ueber `AddHttpClient`) sie anfordert - die Warnung ohne Schluessel darf
    /// also nicht pro Anfrage (z. B. jedem `GET /push/schluessel` beim Seitenaufruf) erneut
    /// auftreten, wie es vor dem Fix der Fall war.
    [Test]
    public void Als_Singleton_registriert_wird_nur_einmal_konstruiert_und_warnt_nur_einmal()
    {
        var log = new LogSpion();
        var sp = new ServiceCollection()
            .AddSingleton(TestKonfiguration.Mit(("VAPID_PUBLIC_KEY", null), ("VAPID_PRIVATE_KEY", null)))
            .AddSingleton<ILogger<PushKonfiguration>>(log)
            .AddSingleton<PushKonfiguration>()
            .BuildServiceProvider();

        var erste = sp.GetRequiredService<PushKonfiguration>();
        var zweite = sp.GetRequiredService<PushKonfiguration>();
        using var scope = sp.CreateScope();
        var dritte = scope.ServiceProvider.GetRequiredService<PushKonfiguration>();

        Assert.That(zweite, Is.SameAs(erste), "ein Singleton liefert bei jeder Anforderung dieselbe Instanz");
        Assert.That(dritte, Is.SameAs(erste), "auch aus einem Kind-Scope heraus dieselbe Instanz");
        Assert.That(log.WarnAufrufe, Is.EqualTo(1), "die Warnung darf trotz mehrfacher Anforderung nur einmal auftreten");
    }
}
