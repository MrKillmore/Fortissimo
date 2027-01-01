namespace Fortissimo.Api.Mail;

/// `inhalt` darf Text (ICS) oder Binaerdaten (PDF) sein.
public sealed record MailAnhang(string Dateiname, byte[] Inhalt, string MimeType);

public sealed record Mail(string An, string Betreff, string Text, string? AntwortAn = null, MailAnhang? Anhang = null);

/// Reiner Transport. Bewusst ohne jede
/// Empfaenger-Logik: wer etwas bekommt, entscheidet die Zustellschicht.
public interface IMailVersand
{
    Task Sende(Mail mail);
    Task SendePasswortReset(string empfaenger, string resetLink);
}
