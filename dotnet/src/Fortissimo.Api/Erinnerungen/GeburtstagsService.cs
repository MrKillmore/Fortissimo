using Fortissimo.Api.Common;
using Fortissimo.Api.Mail;
using Fortissimo.Data;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Erinnerungen;

/// <summary>
/// Das Ergebnis eines Geburtstagslaufs.
/// </summary>
/// <param name="Geburtstagskinder">Wie viele aktive Spieler heute Geburtstag haben.</param>
/// <param name="Mails">Wie viele Mails an den Versand übergeben wurden.</param>
/// <param name="Fehlgeschlagen">Wie viele Mails sich nicht übergeben ließen.</param>
public sealed record GeburtstagsErgebnis(int Geburtstagskinder, int Mails, int Fehlgeschlagen);

/// <summary>
/// Ein Mitglied, das heute Geburtstag hat, wie es in der Geburtstagsmail steht.
/// </summary>
/// <param name="MitgliedId">Die Kennung des Mitglieds.</param>
/// <param name="UserId">Das mit dem Mitglied verknüpfte Benutzerkonto, oder <see langword="null"/>, wenn es keines gibt.</param>
/// <param name="Name">Vor- und Nachname.</param>
/// <param name="Alter">Das Alter, das heute erreicht wird.</param>
public sealed record Geburtstagskind(int MitgliedId, int? UserId, string Name, int Alter);

/// <summary>
/// Die tägliche Geburtstagserinnerung: eine Mail an die Verwaltung mit den aktiven Spielern,
/// die heute Geburtstag haben.
/// </summary>
/// <remarks>
/// Vorgabe des Nutzers (2026-10-15): Die Mail geht nur an Konten mit der Rolle
/// <see cref="Role.VERWALTUNG"/> und nie an das Geburtstagskind selbst. Gibt es kein aktives
/// Verwaltungskonto, bekommen sie stattdessen die Administratoren. Berücksichtigt werden nur
/// aktive Spieler, also der Mitgliedsstatus „aktiv".
///
/// **Je Empfänger ausgenommen, nicht je Lauf:** Jeder bekommt die Liste ohne sich selbst. Ist
/// er das einzige Geburtstagskind, bekommt er gar keine Mail - die Überraschung bleibt eine.
/// Wer wer ist, steht in <c>Mitglied.UserId</c>; ein Konto ohne verknüpftes Mitglied wird
/// nie ausgenommen.
///
/// **Direkt über <see cref="IMailVersand"/>, nicht als <c>Nachricht</c>:** Die Zustellschicht
/// adressiert Mitglieder, hier sind die Empfänger Benutzerkonten (ein Administrator braucht
/// keinen Mitgliedsdatensatz). Die Mail läuft trotzdem durch die <c>MailWeiche</c> -
/// Umleitung und <c>MAIL_MODUS=aus</c> gelten wie für jede andere Post.
///
/// Es gibt keinen Versandvermerk: Der Zeitplan feuert einmal am Tag. Ein Neustart nach
/// 07:00 lässt den Tag aus, statt doppelt zu schicken - wie bei den übrigen Erinnerungen.
/// </remarks>
public sealed class GeburtstagsService(FortissimoDbContext db, IMailVersand mail, Konfiguration konfig, ILogger<GeburtstagsService> logger)
{
    /// <summary>
    /// Der Mitgliedsstatus, der einen aktiven Spieler kennzeichnet (Stammdatenwert aus dem Seed).
    /// </summary>
    public const string StatusAktiv = "aktiv";

    /// <summary>
    /// Verschickt die Geburtstagsmails des heutigen Tages.
    /// </summary>
    /// <param name="jetzt">Der aktuelle Zeitpunkt in UTC; „heute" wird daraus in Europe/Berlin bestimmt.</param>
    /// <returns>Ein Task, der den asynchronen Vorgang darstellt. Sein Ergebnis enthält die Zahlen des Laufs.</returns>
    public async Task<GeburtstagsErgebnis> Versende(DateTime jetzt)
    {
        var heute = Zeitzone.HeuteAlsUtcMitternacht(jetzt);
        var kinder = await Geburtstagskinder(heute);
        if (kinder.Count == 0) return new GeburtstagsErgebnis(0, 0, 0);

        var mails = 0;
        var fehlgeschlagen = 0;

        foreach (var (userId, email) in await Empfaenger())
        {
            var ohneSelbst = kinder.Where(k => k.UserId != userId).ToList();
            if (ohneSelbst.Count == 0) continue;

            var (betreff, text) = Texte.GeburtstagText(ohneSelbst, heute, konfig.Vereinsname, konfig.AppBasisUrl);
            try
            {
                await mail.Sende(new Mail.Mail(email, betreff, text));
                mails += 1;
            }
            catch (Exception fehler)
            {
                // Eine kaputte Adresse darf die anderen nicht um ihre Mail bringen.
                logger.LogError(fehler, "Geburtstagsmail an {Email} konnte nicht verschickt werden", email);
                fehlgeschlagen += 1;
            }
        }

        return new GeburtstagsErgebnis(kinder.Count, mails, fehlgeschlagen);
    }

    /// <summary>
    /// Liefert die aktiven Spieler, die am angegebenen Tag Geburtstag haben, nach Namen sortiert.
    /// </summary>
    /// <param name="heute">Der Berliner Kalendertag als UTC-Mitternacht.</param>
    /// <returns>Ein Task, der den asynchronen Vorgang darstellt. Sein Ergebnis enthält die Geburtstagskinder.</returns>
    private async Task<List<Geburtstagskind>> Geburtstagskinder(DateTime heute)
    {
        // Im Speicher gefiltert: Monat/Tag-Vergleich samt 29.-Februar-Regel uebersetzt sich
        // nicht sauber nach SQL, und der Verein hat ein paar hundert Mitglieder, keine
        // Millionen. Der Status "aktiv" schliesst Passive, Ehrenmitglieder, Kontakte und
        // Ausgetretene aus.
        var mitglieder = await db.Mitglieder.AsNoTracking()
            .Where(m => m.Geburtsdatum != null && m.Mitgliedsstatus.Wert == StatusAktiv)
            .Select(m => new { m.Id, m.UserId, m.Vorname, m.Nachname, Geburtsdatum = m.Geburtsdatum!.Value })
            .ToListAsync();

        return mitglieder
            .Where(m => HatGeburtstag(m.Geburtsdatum, heute))
            .OrderBy(m => m.Nachname).ThenBy(m => m.Vorname)
            .Select(m => new Geburtstagskind(m.Id, m.UserId, $"{m.Vorname} {m.Nachname}", heute.Year - m.Geburtsdatum.Year))
            .ToList();
    }

    /// <summary>
    /// Bestimmt, ob jemand mit dem Geburtsdatum <paramref name="geburtsdatum"/> am Tag <paramref name="heute"/> Geburtstag hat.
    /// </summary>
    /// <remarks>
    /// Wer am 29. Februar geboren ist, wird in Nichtschaltjahren am 28. Februar gemeldet -
    /// sonst erschiene er nur alle vier Jahre.
    /// </remarks>
    /// <param name="geburtsdatum">Das Geburtsdatum.</param>
    /// <param name="heute">Der zu prüfende Tag.</param>
    /// <returns><see langword="true"/>, wenn der Geburtstag auf <paramref name="heute"/> fällt; andernfalls <see langword="false"/>.</returns>
    public static bool HatGeburtstag(DateTime geburtsdatum, DateTime heute)
    {
        if (geburtsdatum.Month == heute.Month && geburtsdatum.Day == heute.Day) return true;
        return geburtsdatum is { Month: 2, Day: 29 } && heute is { Month: 2, Day: 28 } && !DateTime.IsLeapYear(heute.Year);
    }

    /// <summary>
    /// Liefert die Empfänger: die aktiven Verwaltungskonten, oder die aktiven Administratoren, wenn es keine gibt.
    /// </summary>
    /// <returns>Ein Task, der den asynchronen Vorgang darstellt. Sein Ergebnis enthält Kennung und Adresse je Empfänger.</returns>
    private async Task<List<(int UserId, string Email)>> Empfaenger()
    {
        // "Keine Verwalter" heisst: kein AKTIVES Konto. Ein deaktiviertes kann sich nicht
        // anmelden und soll auch keine Vereinspost mehr bekommen.
        var verwaltung = await Konten(Role.VERWALTUNG);
        return verwaltung.Count > 0 ? verwaltung : await Konten(Role.ADMINISTRATOR);
    }

    /// <summary>
    /// Liefert die aktiven Konten einer Rolle.
    /// </summary>
    /// <param name="rolle">Die gesuchte Rolle.</param>
    /// <returns>Ein Task, der den asynchronen Vorgang darstellt. Sein Ergebnis enthält Kennung und Adresse je Konto.</returns>
    private async Task<List<(int UserId, string Email)>> Konten(Role rolle) =>
        (await db.Users.AsNoTracking()
            .Where(u => u.Role == rolle && u.Aktiv)
            .OrderBy(u => u.Id)
            .Select(u => new { u.Id, u.Email })
            .ToListAsync())
        .Select(u => (u.Id, u.Email))
        .ToList();
}
