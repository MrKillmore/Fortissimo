using System.Security.Cryptography;
using System.Text;
using Fortissimo.Api.Common;
using Fortissimo.Api.Mail;
using Fortissimo.Api.Protokoll;
using Fortissimo.Api.Users;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Auth;

public interface IAuthService
{
    Task<User?> ValidateUser(string email, string password);
    TokenPaar Login(User user);
    Task<AccessTokenAntwort> Refresh(JwtNutzlast nutzlast);
    Task PasswortAendern(int userId, PasswortAendernDto dto);
    Task PasswortVergessen(PasswortVergessenDto dto);
    Task PasswortZuruecksetzen(PasswortZuruecksetzenDto dto);
}

public sealed class AuthService(UsersRepository users, TokenDienst token, PasswordResetRepository resets, IMailVersand mail, IProtokoll protokoll, Konfiguration konfig, ILogger<AuthService> logger) : IAuthService
{
    public const int BcryptRunden = 10;

    /// Prueft die Anmeldedaten **und protokolliert das Ergebnis**.
    ///
    /// Die drei Eintraege des Anmeldemoduls standen bis v3.1.37 im Controller, die beiden
    /// des Passwort-Ruecksetzens hier - wer wissen wollte, was Auth protokolliert, musste
    /// zwei Dateien lesen (Befund B6). `Users` macht es umgekehrt geschlossen: alle vier
    /// Eintraege an einem Ort.
    public async Task<User?> ValidateUser(string email, string password)
    {
        var user = await users.FindByEmail(email);
        var gueltig = user is not null && user.Aktiv && BCrypt.Net.BCrypt.Verify(password, user.PasswordHash);

        if (!gueltig)
        {
            // Die Adresse steht im Eintrag, auch wenn es sie nicht gibt: Genau das zeigt,
            // ob jemand Konten durchprobiert.
            await protokoll.Warnung(ProtokollBereich.ANMELDUNG, $"Anmeldung fehlgeschlagen: {email}", benutzer: email);
            return null;
        }

        await protokoll.Info(ProtokollBereich.ANMELDUNG, $"Anmeldung: {user!.Email}", benutzer: user.Email);
        return user;
    }

    private static JwtNutzlast Nutzlast(User u) => new(u.Id, u.Email, u.Role, u.TokenVersion, u.MussPasswortAendern);

    public TokenPaar Login(User user) => new(token.ErzeugeAccessToken(Nutzlast(user)), token.ErzeugeRefreshToken(Nutzlast(user)));

    public async Task<AccessTokenAntwort> Refresh(JwtNutzlast n)
    {
        var user = await users.FindById(n.Sub) ?? throw HttpFehler.NichtAngemeldet("User not found");
        if (!user.Aktiv) throw HttpFehler.NichtAngemeldet("Konto ist deaktiviert");
        if (user.TokenVersion != n.TokenVersion) throw HttpFehler.NichtAngemeldet("Token ist nicht mehr gültig");
        return new AccessTokenAntwort(token.ErzeugeAccessToken(Nutzlast(user)));
    }

    public async Task PasswortAendern(int userId, PasswortAendernDto dto)
    {
        var user = await users.FindById(userId) ?? throw HttpFehler.NichtAngemeldet("User not found");
        if (!BCrypt.Net.BCrypt.Verify(dto.AktuellesPasswort, user.PasswordHash)) throw HttpFehler.NichtAngemeldet("Aktuelles Passwort ist falsch");
        if (BCrypt.Net.BCrypt.Verify(dto.NeuesPasswort, user.PasswordHash)) throw HttpFehler.Ungueltig("Das neue Passwort muss sich vom bisherigen unterscheiden");
        await users.SetPassword(userId, BCrypt.Net.BCrypt.HashPassword(dto.NeuesPasswort, BcryptRunden), false);
        // Ein noch offener Reset-Link darf nach einem bewussten Passwortwechsel nicht weiter gelten.
        await resets.EntwerteAlleOffenen(userId);
        await protokoll.Info(ProtokollBereich.ANMELDUNG, $"Passwort geändert: {user.Email}", benutzer: user.Email);
    }

    /// Öffentlich, weil `Einladung` denselben Tokentyp ausstellt: Der Link aus einer
    /// Einladung wird von `PasswortZuruecksetzen` eingelöst und dort über genau diese
    /// Bildung wiedergefunden. Zwei getrennte Fassungen könnten auseinanderlaufen, und der
    /// Fehler wäre still - der Link führte einfach zu „Der Link ist ungültig".
    public static string Hash(string t) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(t)));

    public async Task PasswortVergessen(PasswortVergessenDto dto)
    {
        var user = await users.FindByEmail(dto.Email);
        if (user is null || !user.Aktiv) return;
        var t = Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        try
        {
            // Nie mehrere gleichzeitig gueltige Links zu einem Konto.
            await resets.EntwerteAlleOffenen(user.Id);
            await resets.Create(user.Id, Hash(t), DateTime.UtcNow.AddHours(1));
        }
        catch (Exception ex)
        {
            // Kein Fehler nach aussen: der Statuscode verriete sonst, dass das Konto existiert.
            logger.LogError(ex, "Passwort-Reset-Token konnte nicht angelegt werden");
            return;
        }
        // Bewusst ohne await: die Antwortzeit dieses Zweigs muss zur Antwortzeit des
        // "unbekanntes Konto"-Zweigs oben passen (Zeit-Seitenkanal). ProtokollService.Schreibe
        // schreibt ueber einen eigenen Scope (eigener DbContext), unabhaengig vom
        // Request-Scope, der endet, sobald die Antwort geschrieben ist - und faengt eigene
        // Fehler selbst ab.
        _ = protokoll.Info(ProtokollBereich.ANMELDUNG, $"Passwort-Reset angefordert: {user.Email}", benutzer: user.Email);
        // Bewusst ohne await: SMTP-Fehler und Antwortzeit duerfen ebenfalls kein
        // Seitenkanal sein. IMailVersand ist scoped (Request-Lebensdauer); die Fortsetzung
        // darf daher nur Konfiguration/ILogger anfassen, nicht mehr den DbContext - im
        // Fehlerpfad deshalb bewusst kein Protokoll, nur der Logger.
        _ = mail.SendePasswortReset(user.Email, $"{konfig.AppBasisUrl}/passwort-zuruecksetzen?token={t}")
            .ContinueWith(x => logger.LogError(x.Exception, "Passwort-Reset-Mail konnte nicht verschickt werden"), TaskContinuationOptions.OnlyOnFaulted);
    }

    public async Task PasswortZuruecksetzen(PasswortZuruecksetzenDto dto)
    {
        var eintrag = await resets.FindByHash(Hash(dto.Token)) ?? throw HttpFehler.Ungueltig("Der Link ist ungültig");
        if (eintrag.UsedAt is not null) throw HttpFehler.Ungueltig("Der Link wurde bereits verwendet");
        if (eintrag.ExpiresAt < DateTime.UtcNow) throw HttpFehler.Ungueltig("Der Link ist abgelaufen");
        var user = await users.FindById(eintrag.UserId) ?? throw HttpFehler.Ungueltig("Der Link ist ungültig");
        if (BCrypt.Net.BCrypt.Verify(dto.NeuesPasswort, user.PasswordHash)) throw HttpFehler.Ungueltig("Das neue Passwort muss sich vom bisherigen unterscheiden");
        await users.SetPassword(eintrag.UserId, BCrypt.Net.BCrypt.HashPassword(dto.NeuesPasswort, BcryptRunden), false);
        // Entwertet den soeben eingeloesten Token mit und alle weiteren offenen desselben Kontos.
        await resets.EntwerteAlleOffenen(eintrag.UserId);
        await protokoll.Info(ProtokollBereich.ANMELDUNG, $"Passwort per Link zurückgesetzt: {user.Email}", benutzer: user.Email);
    }

    private static string Base64UrlEncode(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
