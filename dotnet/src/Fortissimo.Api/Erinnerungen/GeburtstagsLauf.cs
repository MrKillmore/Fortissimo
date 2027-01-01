using Fortissimo.Api.Protokoll;
using Fortissimo.Api.Zeitplan;
using Fortissimo.Shared;
using Fortissimo.Shared.Zeitplaene;

namespace Fortissimo.Api.Erinnerungen;

/// <summary>
/// Der tägliche Anstoß der Geburtstagserinnerung.
/// </summary>
/// <remarks>
/// Eine eigene Aufgabe statt eines dritten Schritts in <see cref="ErinnerungenLauf"/>: Ein
/// Fehler im einen darf den anderen nicht mitreißen. Dieselbe Uhrzeit wie die übrigen
/// Erinnerungen, damit die Mail vor Tagesbeginn da ist.
///
/// Wie <see cref="ErinnerungenLauf"/> schreibt jeder Lauf eine Zeile ins Ereignisprotokoll -
/// auch an Tagen ohne Geburtstag, damit ein ausgefallener Lauf als Lücke auffällt.
/// </remarks>
public sealed class GeburtstagsLauf(GeburtstagsService geburtstage, IProtokoll protokoll, ILogger<GeburtstagsLauf> logger) : IZeitplanAufgabe
{
    /// <inheritdoc/>
    public static string Schluessel => "geburtstage";

    /// <inheritdoc/>
    public static string Bezeichnung => "Geburtstage";

    /// <inheritdoc/>
    public static string Beschreibung => "Schickt der Verwaltung eine Mail mit den Geburtstagen des Tages.";

    /// <inheritdoc/>
    public static bool StandardAktiv => true;

    /// <summary>
    /// Der Standardtakt: täglich um 07:00 Europe/Berlin.
    /// </summary>
    public static Takt StandardTakt => Takt.Taeglich(new TimeOnly(7, 0));

    /// <inheritdoc/>
    public async Task<LaufErgebnis> Ausfuehren(CancellationToken ct)
    {
        try
        {
            var ergebnis = await geburtstage.Versende(DateTime.UtcNow);
            var meldung = Meldung(ergebnis);
            logger.LogInformation("{Meldung}", meldung);
            if (ergebnis.Fehlgeschlagen > 0)
                await protokoll.Warnung(ProtokollBereich.ERINNERUNGEN, meldung);
            else
                await protokoll.Info(ProtokollBereich.ERINNERUNGEN, meldung);
            return ergebnis.Fehlgeschlagen > 0 ? LaufErgebnis.Fehler(meldung) : LaufErgebnis.Ok(meldung);
        }
        catch (Exception fehler)
        {
            logger.LogError(fehler, "Der taegliche Geburtstagslauf ist abgebrochen");
            await protokoll.Fehler(ProtokollBereich.ERINNERUNGEN, "Der tägliche Geburtstagslauf ist abgebrochen", fehler.ToString());
            return LaufErgebnis.Fehler("Der Geburtstagslauf ist abgebrochen: " + fehler.Message);
        }
    }

    /// <summary>
    /// Liefert die Protokollzeile zu einem Lauf.
    /// </summary>
    /// <param name="e">Das Ergebnis des Laufs.</param>
    /// <returns>Der Text der Protokollzeile.</returns>
    public static string Meldung(GeburtstagsErgebnis e) =>
        e.Geburtstagskinder == 0
            ? "Geburtstage: heute keiner"
            : $"Geburtstage: {e.Geburtstagskinder} Geburtstagskind(er), {e.Mails} Mail(s) an die Verwaltung"
              + (e.Fehlgeschlagen > 0 ? $", {e.Fehlgeschlagen} fehlgeschlagen" : "");
}
