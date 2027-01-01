using System.Text;
using Fortissimo.Api.Mail;
using Microsoft.Extensions.Configuration;

namespace Fortissimo.Api.Common;

/// Liest die Umgebungsvariablen aus docker-compose.yml. Schluessel und Defaults
/// entsprechen dem TS-Backend (process.env.* an den jeweiligen Einsatzstellen).
public sealed class Konfiguration
{
    public string DatabaseUrl { get; }
    public string JwtAccessSecret { get; }
    public string JwtRefreshSecret { get; }
    public string SeedAdminEmail { get; }
    public string SeedAdminPassword { get; }
    public int Port { get; }
    public string MinioEndpoint { get; }
    public int MinioPort { get; }
    public bool MinioUseSsl { get; }
    public string MinioAccessKey { get; }
    public string MinioSecretKey { get; }
    public string MinioBucket { get; }
    public int MaxUploadMb { get; }

    /// `MaxUploadMb` in Byte, an einer Stelle berechnet, damit Kestrel, FormOptions und
    /// der Upload-Endpunkt (siehe DateianhaengeService) garantiert dieselbe Grenze sehen.
    public long MaxUploadBytes => MaxUploadMb * 1024L * 1024L;
    public string Vereinsname { get; }
    public string SmtpHost { get; }
    public int SmtpPort { get; }
    public bool SmtpSecure { get; }
    public string? SmtpUser { get; }
    public string? SmtpPasswort { get; }
    public string MailAbsender { get; }

    /// Wohin ausgehende Post geht - siehe `Mail/MailWeiche.cs`. Vorgabe ist `Normal`;
    /// eine Installation, die niemanden erreichen soll, setzt `MAIL_MODUS` ausdruecklich.
    public MailModus MailModus { get; }

    /// Zieladresse fuer `MAIL_MODUS=umleitung`. Faellt auf den Seed-Administrator
    /// zurueck: Wer umleitet, aber kein Ziel nennt, meint mit ueberwaeltigender
    /// Wahrscheinlichkeit sich selbst - und eine leere Adresse liesse den Versand
    /// scheitern statt ihn umzulenken.
    public string MailUmleitungAn { get; }
    public string AppBasisUrl { get; }
    public string? VapidPublicKey { get; }
    public string? VapidPrivateKey { get; }

    /// Multipliziert die Auth-Ratelimits (Task 8). In Task 5 ungenutzt, aber schon
    /// hier verankert, damit Task 8 und die Test-Fabrik sich darauf verlassen koennen.
    public int RateLimitFaktor { get; }

    public Konfiguration(IConfiguration c)
    {
        DatabaseUrl = Pflicht(c, "DATABASE_URL");
        JwtAccessSecret = MindestensLang(Pflicht(c, "JWT_ACCESS_SECRET"), "JWT_ACCESS_SECRET");
        JwtRefreshSecret = MindestensLang(Pflicht(c, "JWT_REFRESH_SECRET"), "JWT_REFRESH_SECRET");
        SeedAdminEmail = c["SEED_ADMIN_EMAIL"] ?? "admin@fortissimo.local";
        SeedAdminPassword = c["SEED_ADMIN_PASSWORD"] ?? "change-me-please";
        Port = Ganzzahl(c, "PORT", 3001);
        MinioEndpoint = c["MINIO_ENDPOINT"] ?? "localhost";
        MinioPort = Ganzzahl(c, "MINIO_PORT", 9000);
        MinioUseSsl = c["MINIO_USE_SSL"] == "true";
        MinioAccessKey = c["MINIO_ACCESS_KEY"] ?? "";
        MinioSecretKey = c["MINIO_SECRET_KEY"] ?? "";
        MinioBucket = c["MINIO_BUCKET"] ?? "dateianhaenge";
        MaxUploadMb = Ganzzahl(c, "MAX_UPLOAD_MB", 25);
        Vereinsname = c["VEREINSNAME"] ?? "Fortissimo";
        SmtpHost = c["SMTP_HOST"] ?? "mailpit";
        SmtpPort = Ganzzahl(c, "SMTP_PORT", 1025);
        SmtpSecure = c["SMTP_SECURE"] == "true";
        SmtpUser = string.IsNullOrEmpty(c["SMTP_USER"]) ? null : c["SMTP_USER"];
        SmtpPasswort = string.IsNullOrEmpty(c["SMTP_PASSWORT"]) ? null : c["SMTP_PASSWORT"];
        MailAbsender = c["MAIL_ABSENDER"] ?? "noreply@fortissimo.local";
        MailModus = LiesMailModus(c["MAIL_MODUS"]);
        MailUmleitungAn = string.IsNullOrWhiteSpace(c["MAIL_UMLEITUNG_AN"]) ? SeedAdminEmail : c["MAIL_UMLEITUNG_AN"]!;
        // TrimEnd hier statt an jeder Verwendungsstelle: eine konfigurierte Basis-URL mit
        // Schraegstrich (z. B. "https://host/") wuerde sonst zu "//pfad" fuehren, sobald ein
        // Aufrufer den Pfad direkt anhaengt statt (wie Erinnerungen/Texte.cs bislang) selbst
        // zu trimmen - siehe Auth/AuthService.cs, das bisher ungetrimmt interpolierte.
        AppBasisUrl = (c["APP_BASIS_URL"] ?? "http://localhost:8080").TrimEnd('/');
        VapidPublicKey = string.IsNullOrEmpty(c["VAPID_PUBLIC_KEY"]) ? null : c["VAPID_PUBLIC_KEY"];
        VapidPrivateKey = string.IsNullOrEmpty(c["VAPID_PRIVATE_KEY"]) ? null : c["VAPID_PRIVATE_KEY"];
        RateLimitFaktor = Ganzzahl(c, "RATE_LIMIT_FAKTOR", 1);
    }

    private static string Pflicht(IConfiguration c, string schluessel) =>
        c[schluessel] is { Length: > 0 } wert ? wert : throw new InvalidOperationException($"{schluessel} fehlt");

    // Microsoft.IdentityModel.Tokens verweigert HS256 ohnehin erst beim ersten Login/Refresh
    // mit einer kryptischen IDX10720-Meldung - dieser Start-Check bricht sofort und deutlich ab.
    public const int MindestSchluessellaengeBytes = 32;

    private static string MindestensLang(string wert, string schluessel) =>
        Encoding.UTF8.GetByteCount(wert) >= MindestSchluessellaengeBytes
            ? wert
            : throw new InvalidOperationException(
                $"{schluessel} ist kuerzer als {MindestSchluessellaengeBytes} Byte - mit 'openssl rand -base64 32' ein neues Secret erzeugen.");

    private static int Ganzzahl(IConfiguration c, string schluessel, int standard) =>
        int.TryParse(c[schluessel], out var wert) ? wert : standard;

    /// **Ein unbekannter Wert ist ein Startabbruch, kein stiller Rueckfall auf `Normal`.**
    /// Ein Tippfehler in `MAIL_MODUS` (`"ausg"`, `"off"`, `"umleiten"`) wuerde sonst
    /// genau das Gegenteil dessen bewirken, was jemand wollte: Post an echte Empfaenger.
    /// Lieber startet das Backend nicht.
    private static MailModus LiesMailModus(string? wert)
    {
        if (string.IsNullOrWhiteSpace(wert)) return MailModus.Normal;
        if (Enum.TryParse<MailModus>(wert.Trim(), ignoreCase: true, out var modus)) return modus;

        throw new InvalidOperationException(
            $"MAIL_MODUS hat den unbekannten Wert \"{wert}\". Erlaubt sind: " +
            string.Join(", ", Enum.GetNames<MailModus>().Select(n => n.ToLowerInvariant())) + ".");
    }
}
