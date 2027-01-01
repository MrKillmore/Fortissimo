using System.Security.Cryptography;
using Fortissimo.Api.Common;
using Fortissimo.Api.Mail;
using Fortissimo.Api.Protokoll;
using Fortissimo.Shared;

namespace Fortissimo.Api.Auth;

/// <summary>
/// Die Einladung an ein frisch angelegtes Konto: eine Mail mit einem einmaligen Link, über
/// den die Person ihr Passwort selbst vergibt.
///
/// **Warum ein Link und kein Passwort im Klartext** (Entscheidung des Nutzers vom
/// 2026-09-16): Ein Passwort in einer Mail bleibt dauerhaft im Postfach und auf jedem
/// Mailserver dazwischen stehen. Der Link verfällt und lässt sich nur einmal einlösen.
/// Anlass war, dass jeder neue Zugang bis dahin von Hand mitgeteilt werden musste.
///
/// **Warum derselbe Token wie bei „Passwort vergessen"** statt eines eigenen Mechanismus:
/// Die Einlöseseite, die Entwertung nach Gebrauch und die Prüfung auf Ablauf gibt es
/// bereits und sind erprobt. Ein zweiter Weg daneben wäre eine zweite Stelle, an der
/// dasselbe schiefgehen kann. Nur die Frist ist eine andere - siehe <see cref="Frist"/>.
///
/// **Warum über `Sende(Mail)` und nicht als eigene `IMailVersand`-Methode** wie
/// `SendePasswortReset`: Jede Spezialmethode zwingt `MailWeiche` zu einem eigenen Zweig,
/// der die Umleitung ein weiteres Mal nachbaut (dort steht schon „deshalb hier dieselbe
/// Entscheidung noch einmal"). Eine gewöhnliche `Mail` läuft durch die vorhandene Weiche -
/// samt Betreffzusatz und Vorspann, ohne eine Zeile Wiederholung.
/// </summary>
public sealed class Einladung(
    PasswordResetRepository resets,
    IMailVersand mail,
    IProtokoll protokoll,
    Konfiguration konfig,
    ILogger<Einladung> logger)
{
    /// Sieben Tage statt der einen Stunde beim Zurücksetzen. Das Zurücksetzen folgt einer
    /// Handlung, die gerade eben stattfand - da ist eine Stunde reichlich. Eine Einladung
    /// trifft jemanden unvorbereitet: Sie kann übers Wochenende liegen bleiben oder im
    /// Urlaub ankommen. Verfällt sie zu schnell, landet der Fall wieder auf dem Tisch des
    /// Administrators - also genau da, wo er weg sollte.
    public static readonly TimeSpan Frist = TimeSpan.FromDays(7);

    /// <summary>
    /// Legt einen Einladungslink an und verschickt ihn. Wirft nicht: Ein fehlgeschlagener
    /// Versand darf das Anlegen des Kontos nicht rückgängig machen - das Konto ist dann da
    /// und der Administrator kann die Einladung über „Passwort zurücksetzen" erneut
    /// auslösen. Was schiefging, steht im Protokoll und im Log.
    /// </summary>
    /// <returns>true, wenn die Mail übergeben werden konnte.</returns>
    public async Task<bool> Sende(int userId, string email)
    {
        try
        {
            var klartext = Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
            // Nie mehrere gleichzeitig gültige Links zu einem Konto - dieselbe Regel wie
            // beim Zurücksetzen. Wird ein Konto zweimal eingeladen, gilt nur die zweite.
            await resets.EntwerteAlleOffenen(userId);
            // Bewusst AuthService.Hash: Die Einlöseseite sucht den Eintrag über genau diese
            // Bildung. Eine eigene Fassung hier könnte abweichen, ohne dass es auffällt.
            await resets.Create(userId, AuthService.Hash(klartext), DateTime.UtcNow.Add(Frist));

            await mail.Sende(Nachricht(konfig.Vereinsname, email,
                $"{konfig.AppBasisUrl}/passwort-zuruecksetzen?token={klartext}"));

            // BENUTZER, nicht ANMELDUNG: Eine Einladung löst ein Administrator aus, sie
            // gehört zur Kontenverwaltung. Unter ANMELDUNG steht, was die Person selbst tut.
            await protokoll.Info(ProtokollBereich.BENUTZER, $"Zugangsdaten versendet: {email}", benutzer: email);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Einladung an {Email} konnte nicht verschickt werden", email);
            try
            {
                await protokoll.Warnung(ProtokollBereich.BENUTZER,
                    $"Zugangsdaten konnten nicht versendet werden: {email}", ex.Message);
            }
            catch (Exception protokollFehler)
            {
                // Ein kaputtes Protokoll darf den Aufrufer nicht umreissen - dieselbe
                // Ueberlegung wie in MailWeiche.Protokolliere.
                logger.LogError(protokollFehler, "Protokolleintrag zur fehlgeschlagenen Einladung schlug ebenfalls fehl");
            }
            return false;
        }
    }

    /// Als eigene, statische Methode, damit der Wortlaut prüfbar ist, ohne SMTP, Datenbank
    /// oder Zufall anzufassen.
    ///
    /// Voll qualifiziert: `Mail` ist zugleich der Namensraum (Fortissimo.Api.Mail) und der
    /// Typ darin - der bare Name wäre CS0118, dieselbe Falle wie bei `Api` im Frontend.
    public static Mail.Mail Nachricht(string vereinsname, string empfaenger, string link) =>
        new Mail.Mail(empfaenger, $"{vereinsname}: Dein Zugang", string.Join('\n',
            $"Für dich wurde ein Zugang zur Vereinsverwaltung von {vereinsname} angelegt.", "",
            "Über diesen Link vergibst du dein Passwort:", link, "",
            $"Der Link gilt {Frist.Days} Tage und kann nur einmal verwendet werden.",
            "Ist er abgelaufen, kannst du auf der Anmeldeseite über „Passwort vergessen\"",
            "jederzeit einen neuen anfordern.", "",
            "Danach meldest du dich mit deiner E-Mail-Adresse und dem selbst",
            "vergebenen Passwort an.", "", vereinsname));

    private static string Base64UrlEncode(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
