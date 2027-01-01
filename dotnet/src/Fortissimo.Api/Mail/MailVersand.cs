using Fortissimo.Api.Common;
using Fortissimo.Api.Protokoll;
using Fortissimo.Shared;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Fortissimo.Api.Mail;

/// Reiner Transport. Der Absender bleibt fest (SPF/DKIM), die Person steht im Reply-To;
/// die SMTP-Zugangsdaten stehen allein in der Konfiguration.
public sealed class MailVersand(Konfiguration konfig, IProtokoll protokoll, ILogger<MailVersand> logger) : IMailVersand
{
    public async Task Sende(Mail mail)
    {
        try { await Versende(BaueNachricht(konfig.MailAbsender, mail)); }
        catch (Exception ex)
        {
            await ProtokolliereFehlerOhneZuStoeren(mail, ex);
            throw;
        }
    }

    /// Ein kaputtes Protokoll darf die SMTP-Ausnahme nicht ueberdecken. Fire-and-Forget
    /// scheidet aus - es benutzte den Datenbankkontext des Protokolls parallel zu dieser
    /// Methode -, also sequenziell, aber mit eigenem Fangnetz.
    private async Task ProtokolliereFehlerOhneZuStoeren(Mail mail, Exception ex)
    {
        try { await protokoll.Fehler(ProtokollBereich.MAIL, $"E-Mail an {mail.An} fehlgeschlagen: {mail.Betreff}", ex.Message); }
        catch (Exception protokollFehler) { logger.LogError(protokollFehler, "Protokolleintrag zum Mail-Fehler konnte nicht geschrieben werden"); }
    }

    public async Task SendePasswortReset(string empfaenger, string resetLink)
    {
        await Versende(BaueResetNachricht(konfig.MailAbsender, konfig.Vereinsname, empfaenger, resetLink));
        logger.LogInformation("Passwort-Reset-Mail an {Empfaenger} verschickt", empfaenger);
    }

    public static MimeMessage BaueNachricht(string absender, Mail mail)
    {
        var m = new MimeMessage();
        m.From.Add(MailboxAddress.Parse(absender));
        m.To.Add(MailboxAddress.Parse(mail.An));
        if (mail.AntwortAn is not null) m.ReplyTo.Add(MailboxAddress.Parse(mail.AntwortAn));
        m.Subject = mail.Betreff;
        var body = new BodyBuilder { TextBody = mail.Text };
        if (mail.Anhang is { } a) body.Attachments.Add(a.Dateiname, a.Inhalt, ContentType.Parse(a.MimeType));
        m.Body = body.ToMessageBody();
        return m;
    }

    public static MimeMessage BaueResetNachricht(string absender, string vereinsname, string empfaenger, string resetLink) =>
        BaueNachricht(absender, new Mail(empfaenger, $"{vereinsname}: Passwort zurücksetzen", string.Join('\n',
            "Für dein Konto wurde ein neues Passwort angefordert.", "",
            "Über diesen Link kannst du ein neues Passwort vergeben:", resetLink, "",
            "Der Link ist eine Stunde gültig und kann nur einmal verwendet werden.",
            "Wenn du das nicht warst, kannst du diese E-Mail ignorieren.", "", vereinsname)));

    private async Task Versende(MimeMessage m)
    {
        using var client = new SmtpClient();
        await client.ConnectAsync(konfig.SmtpHost, konfig.SmtpPort, konfig.SmtpSecure ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTlsWhenAvailable);
        if (!string.IsNullOrEmpty(konfig.SmtpUser)) await client.AuthenticateAsync(konfig.SmtpUser, konfig.SmtpPasswort ?? string.Empty);
        await client.SendAsync(m);
        await client.DisconnectAsync(true);
    }
}
