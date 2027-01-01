using Fortissimo.Api.Protokoll;
using Fortissimo.Api.Zeitplan;
using Fortissimo.Shared;
using Fortissimo.Shared.Zeitplaene;

namespace Fortissimo.Api.Nachrichten;

/// 03:30 Berlin - nach Mitternacht, vor der Protokoll-Bereinigung (03:40) und dem
/// Erinnerungslauf (07:00).
///
/// Faengt jeden Fehler selbst ab: Der Lauf darf den Zeitplandienst nicht stillegen, morgen
/// wird es erneut versucht - und der Fehlschlag soll zusaetzlich fachlich im Protokoll
/// stehen, nicht nur im Log.
public sealed class NachrichtenBereinigung(NachrichtenService service, IProtokoll protokoll, ILogger<NachrichtenBereinigung> logger) : IZeitplanAufgabe
{
    public static string Schluessel => "nachrichten-bereinigung";
    public static string Bezeichnung => "Nachrichten aufräumen";
    public static string Beschreibung => "Entfernt abgelaufene Nachrichten aus den Postfächern.";
    public static bool StandardAktiv => true;
    public static Takt StandardTakt => Takt.Taeglich(new TimeOnly(3, 30));

    public async Task<LaufErgebnis> Ausfuehren(CancellationToken ct)
    {
        try
        {
            var ergebnis = await service.Bereinige(DateTime.UtcNow);
            logger.LogInformation("Nachrichten-Bereinigung: {Anzahl} Nachrichten entfernt", ergebnis.Geloescht);
            var meldung = $"Nachrichten-Bereinigung: {ergebnis.Geloescht} Nachrichten entfernt";
            await protokoll.Info(ProtokollBereich.NACHRICHTEN, meldung);
            return LaufErgebnis.Ok(meldung);
        }
        catch (Exception fehler)
        {
            logger.LogError(fehler, "Die naechtliche Nachrichten-Bereinigung ist abgebrochen");
            await protokoll.Fehler(ProtokollBereich.NACHRICHTEN, "Die nächtliche Nachrichten-Bereinigung ist abgebrochen", fehler.ToString());
            return LaufErgebnis.Fehler("Die Nachrichten-Bereinigung ist abgebrochen: " + fehler.Message);
        }
    }
}
