using Fortissimo.Api.Zeitplan;
using Fortissimo.Shared.Zeitplaene;

namespace Fortissimo.Api.Protokoll;

/// <summary>
/// Entfernt abgelaufene Einträge aus dem Ereignisprotokoll.
/// </summary>
/// <remarks>
/// Standardmäßig 03:40 Berlin: nach der Nachrichten-Bereinigung (03:30), vor dem Erinnerungslauf (07:00).
/// </remarks>
/// <param name="protokoll">Das Ereignisprotokoll.</param>
public sealed class ProtokollBereinigung(IProtokoll protokoll) : IZeitplanAufgabe
{
    /// <inheritdoc/>
    public static string Schluessel => "protokoll-bereinigung";

    /// <inheritdoc/>
    public static string Bezeichnung => "Protokoll aufräumen";

    /// <inheritdoc/>
    public static string Beschreibung => "Entfernt abgelaufene Einträge aus dem Ereignisprotokoll.";

    /// <inheritdoc/>
    public static bool StandardAktiv => true;

    /// <inheritdoc/>
    public static Takt StandardTakt => Takt.Taeglich(new TimeOnly(3, 40));

    /// <inheritdoc/>
    public async Task<LaufErgebnis> Ausfuehren(CancellationToken ct)
    {
        var ergebnis = await protokoll.Bereinige(DateTime.UtcNow, null);
        return LaufErgebnis.Ok($"Protokoll-Bereinigung: {ergebnis.Geloescht} Einträge entfernt");
    }
}
