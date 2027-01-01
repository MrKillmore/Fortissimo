using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Api.Tests.Infrastruktur;

public class ApiFabrik : WebApplicationFactory<Program>
{
    public string Verbindung { get; }

    /// Ob `IPush` auf dem echten `PushDienst` bleibt statt auf `Fakes.Push` (siehe
    /// `Fakes.Einhaengen`). Pro Instanz statt global: jede `ApiFabrik` entscheidet fuer
    /// sich, ohne einen Prozess-weiten Schalter zu setzen und zuruecksetzen zu muessen.
    private readonly bool pushEcht;

    /// Multiplikator fuer die drei Auth-Ratelimits (RATE_LIMIT_FAKTOR, siehe RateLimits).
    /// Hoch genug, dass die gewoehnlichen Auth-Tests (die alle denselben geseedeten Admin
    /// benutzen) nicht versehentlich anschlagen; der dedizierte Ratelimit-Test baut sich
    /// mit Faktor 1 seine eigene Fabrik.
    private readonly int rateLimitFaktor;

    /// Ueberschreibt MAX_UPLOAD_MB fuer Tests, die die Obergrenze gezielt klein halten
    /// wollen (siehe DateianhaengeControllerTests) - null laesst den Konfiguration-Default.
    private readonly int? maxUploadMb;

    /// Ob `IMailVersand` auf der echten Verdrahtung bleibt statt auf `Fakes.Mail` -
    /// siehe `Fakes.Einhaengen`.
    private readonly bool mailEcht;

    private readonly Fakes fakes = new();

    public MailFake Mail => fakes.Mail;
    public SpeicherFake Speicher => fakes.Speicher;
    public PushFake Push => fakes.Push;

    public ApiFabrik(string verbindung, bool pushEcht = false, int rateLimitFaktor = 100, int? maxUploadMb = null, bool mailEcht = false)
    {
        Verbindung = verbindung; this.pushEcht = pushEcht; this.rateLimitFaktor = rateLimitFaktor; this.maxUploadMb = maxUploadMb; this.mailEcht = mailEcht;
    }

    protected override void ConfigureWebHost(IWebHostBuilder b)
    {
        // Haelt Program.cs davon ab, MinioStorage (und damit eine echte MinIO-Verbindung)
        // zu registrieren - siehe die IsEnvironment("Test")-Weiche dort.
        b.UseEnvironment("Test");
        b.UseSetting("DATABASE_URL", Verbindung);
        b.UseSetting("JWT_ACCESS_SECRET", "test-access-secret-mindestens-32-zeichen!!");
        b.UseSetting("JWT_REFRESH_SECRET", "test-refresh-secret-mindestens-32-zeichen!");
        b.UseSetting("SEED_ADMIN_EMAIL", "admin@test.local");
        b.UseSetting("SEED_ADMIN_PASSWORD", "change-me-please");
        b.UseSetting("PORT", "0");
        b.UseSetting("RATE_LIMIT_FAKTOR", rateLimitFaktor.ToString());
        if (maxUploadMb is { } mb) b.UseSetting("MAX_UPLOAD_MB", mb.ToString());
        b.ConfigureServices(s => fakes.Einhaengen(s, pushEcht, mailEcht));
        // WireVertragController lebt nur in dieser Testassembly - so kann der Wire-Vertrag
        // (Modellbindung, Validierung, unbekanntes Feld, ...) end-to-end geprueft werden,
        // ohne Program.cs einen Test-Endpunkt unterzujubeln.
        b.ConfigureServices(s => s.AddControllers().AddApplicationPart(typeof(ApiFabrik).Assembly));
        // Jeder Testhost bekommt seine eigene, frische Datenbank (siehe Neu()) - rein
        // testseitige Entschaerfung von EF's ManyServiceProvidersCreatedWarning, siehe TestDbWarnungen.
        b.ConfigureServices(s => s.MitEntschaerfterEfWarnung());
    }

    public static async Task<ApiFabrik> Neu(string praefix, bool pushEcht = false, int rateLimitFaktor = 100, int? maxUploadMb = null, bool mailEcht = false) =>
        new(await Datenbanken.NeuLeer(praefix), pushEcht, rateLimitFaktor, maxUploadMb, mailEcht);
}
