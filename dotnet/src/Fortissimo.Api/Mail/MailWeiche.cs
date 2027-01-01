using Fortissimo.Api.Common;
using Fortissimo.Api.Protokoll;
using Fortissimo.Shared;

namespace Fortissimo.Api.Mail;

/// Wohin Post tatsaechlich geht - die Schutzschaltung vor dem Transport.
///
/// **Warum es das gibt:** Die Produktivinstallation ist ein Testsystem
/// (siehe docs/konzept/20). Ohne diese Weiche schreibt der naechtliche
/// `ErinnerungenLauf` alle Mitglieder an und `KundenpostService` echte Kunden -
/// aus einem System, in dem gerade jemand Daten ausprobiert. Der Nutzer hat das
/// am 2026-09-15 abgestellt: „dafuer sorgen, dass der Mailversand im
/// Produktivsystem erstmal nicht funktioniert".
///
/// **Warum eine feste Adresse und nicht „der angemeldete Benutzer":** Fuer die
/// beiden wichtigsten Faelle gibt es keinen. `ErinnerungenLauf` ist eine
/// zeitgesteuerte Aufgabe und laeuft nachts ohne jede Anmeldung - und genau die
/// schreibt alle Mitglieder an. Und wer sein Passwort zuruecksetzt, ist per
/// Definition nicht angemeldet; eine an „den angemeldeten Benutzer" umgeleitete
/// Reset-Mail ginge ins Leere und der Reset waere kaputt. Eine feste Adresse ist
/// in jedem Fall definiert.
///
/// **Als Dekorator, nicht im `MailVersand`:** Dessen Kommentar sagt „Reiner
/// Transport", und das soll er bleiben. Wer etwas bekommt, entscheidet diese
/// Schicht - dieselbe Trennung, die `IMailVersand` schon zwischen Transport und
/// Zustellschicht zieht.
public sealed class MailWeiche(
    IMailVersand transport,
    Konfiguration konfig,
    IProtokoll protokoll,
    ILogger<MailWeiche> logger) : IMailVersand
{
    public async Task Sende(Mail mail)
    {
        switch (konfig.MailModus)
        {
            case MailModus.Aus:
                await Verwerfe(mail.An, mail.Betreff);
                return;

            case MailModus.Umleitung:
                await transport.Sende(mail with
                {
                    An = konfig.MailUmleitungAn,
                    Betreff = Betreffzusatz(mail.An, mail.Betreff),
                    Text = Textvorspann(mail.An) + mail.Text,
                });
                Protokolliere(mail.An);
                return;

            default:
                await transport.Sende(mail);
                return;
        }
    }

    /// Der Reset-Weg baut seine Nachricht selbst (`SendePasswortReset`), deshalb hier
    /// dieselbe Entscheidung noch einmal statt einer gemeinsamen Hilfsmethode: Es gibt
    /// keine `Mail`, an der sich Betreff und Text umschreiben liessen.
    ///
    /// **Umgeleitet wird auch der Reset.** Man koennte ihn ausnehmen - er geht ja nur an
    /// den, der ihn angefordert hat. Aber auf einem Testsystem ist genau das der Weg, auf
    /// dem ein Mitglied eine Mail bekaeme, ohne dass es jemand wollte: Es genuegt, dass
    /// jemand seine Adresse in das Formular tippt.
    public async Task SendePasswortReset(string empfaenger, string resetLink)
    {
        switch (konfig.MailModus)
        {
            case MailModus.Aus:
                await Verwerfe(empfaenger, "Passwort zurücksetzen");
                return;

            case MailModus.Umleitung:
                await transport.SendePasswortReset(konfig.MailUmleitungAn, resetLink);
                logger.LogWarning("Passwort-Reset fuer {Empfaenger} umgeleitet an {Ziel}", empfaenger, konfig.MailUmleitungAn);
                Protokolliere(empfaenger);
                return;

            default:
                await transport.SendePasswortReset(empfaenger, resetLink);
                return;
        }
    }

    /// Verworfen, aber nicht verschwiegen: Der Eintrag im Ereignisprotokoll ist die
    /// einzige Spur, die ein Administrator spaeter noch sieht. Ohne ihn liesse sich
    /// „die Erinnerung kam nicht an" nicht von „der Versand ist abgestellt"
    /// unterscheiden.
    private async Task Verwerfe(string an, string betreff)
    {
        logger.LogWarning("Mailversand ist abgestellt (MAIL_MODUS=aus) - nicht gesendet an {An}: {Betreff}", an, betreff);
        await Protokolliere(ProtokollBereich.MAIL, $"E-Mail nicht gesendet (Versand abgestellt): {betreff}", $"Empfänger wäre gewesen: {an}");
    }

    private void Protokolliere(string eigentlicherEmpfaenger) =>
        logger.LogWarning("Mail umgeleitet: statt an {An} an {Ziel}", eigentlicherEmpfaenger, konfig.MailUmleitungAn);

    /// Ein kaputtes Protokoll darf den Versand nicht umreissen - dieselbe Ueberlegung
    /// wie in `MailVersand.ProtokolliereFehlerOhneZuStoeren`.
    private async Task Protokolliere(ProtokollBereich bereich, string text, string details)
    {
        try { await protokoll.Warnung(bereich, text, details); }
        catch (Exception ex) { logger.LogError(ex, "Protokolleintrag zum abgestellten Mailversand konnte nicht geschrieben werden"); }
    }

    /// Der eigentliche Empfaenger gehoert in den Betreff, nicht nur ins Log: Wer die
    /// umgeleitete Mail im Postfach sieht, muss ohne Serverzugang erkennen, wen sie
    /// eigentlich erreicht haette.
    private static string Betreffzusatz(string eigentlichAn, string betreff) =>
        $"[Umgeleitet: {eigentlichAn}] {betreff}";

    private static string Textvorspann(string eigentlichAn) => string.Join('\n',
        "────────────────────────────────────────",
        "Diese E-Mail wurde umgeleitet.",
        $"Eigentlicher Empfänger: {eigentlichAn}",
        "Grund: Auf dieser Installation ist der Mailversand an echte Empfänger",
        "abgestellt (MAIL_MODUS=umleitung).",
        "────────────────────────────────────────",
        "", "");
}
