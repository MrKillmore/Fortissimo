namespace Fortissimo.Shared;

/// <summary>
/// Hilfsmethoden zum <see cref="TerminStatus"/>.
/// </summary>
public static class TerminStatusErweiterungen
{
    /// <summary>
    /// Bestimmt, ob der Termin stattgefunden hat: „durchgeführt“ und „abgeschlossen“ sind beide ein durchgeführter Termin.
    /// </summary>
    /// <param name="status">Der Status des Termins.</param>
    /// <returns><see langword="true"/>, wenn der Termin durchgeführt oder abgeschlossen ist; andernfalls <see langword="false"/>.</returns>
    public static bool IstDurchgefuehrt(this TerminStatus status) =>
        status is TerminStatus.DURCHGEFUEHRT or TerminStatus.ABGESCHLOSSEN;
}
