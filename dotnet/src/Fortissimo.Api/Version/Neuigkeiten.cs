namespace Fortissimo.Api.Version;

/// <summary>
/// Entscheidet, ob ein Benutzer auf „Was ist neu“ hingewiesen wird: genau dann, wenn die laufende Version eine andere ist als die, bei der er es zuletzt gesehen hat.
/// </summary>
public static class Neuigkeiten
{
    /// <summary>
    /// Bestimmt, ob es für den Benutzer ungesehene Neuigkeiten gibt.
    /// </summary>
    /// <param name="zuletztGesehen">Die Version, bei der der Benutzer „Was ist neu“ zuletzt gesehen hat, oder <see langword="null"/>, wenn noch nie.</param>
    /// <param name="aktuell">Die laufende Version der Anwendung; „unbekannt“ löst keinen Hinweis aus.</param>
    /// <returns><see langword="true"/>, wenn die laufende Version bekannt ist und von der zuletzt gesehenen abweicht; andernfalls <see langword="false"/>.</returns>
    public static bool Zeigen(string? zuletztGesehen, string aktuell) =>
        System.Version.TryParse(aktuell, out _) && !string.Equals(zuletztGesehen, aktuell, StringComparison.Ordinal);
}
