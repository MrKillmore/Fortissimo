namespace Fortissimo.Api.Zeitplan;

/// <summary>
/// Weckt wartende Läufe auf, wenn die Verwaltung eine Einstellung ändert, damit sie sofort gilt.
/// </summary>
/// <remarks>
/// Es läuft genau eine Anwendungsinstanz, deshalb genügt ein Signal im Speicher. Wer wartet, holt sich
/// <see cref="Aenderung"/> <b>vor</b> dem Lesen der Einstellung: Eine Änderung zwischen Lesen und Warten
/// geht sonst verloren.
/// </remarks>
public sealed class ZeitplanSignal
{
    private readonly object sperre = new();
    private TaskCompletionSource aenderung = Neu();

    private static TaskCompletionSource Neu() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Gets eine Aufgabe, die endet, sobald die nächste Änderung gemeldet wird.</summary>
    public Task Aenderung
    {
        get
        {
            lock (sperre) return aenderung.Task;
        }
    }

    /// <summary>Meldet eine Änderung und weckt alle, die auf <see cref="Aenderung"/> warten.</summary>
    public void Melden()
    {
        TaskCompletionSource alt;
        lock (sperre)
        {
            alt = aenderung;
            aenderung = Neu();
        }
        alt.TrySetResult();
    }

    /// <summary>Wartet auf eine Änderung, höchstens die angegebene Dauer.</summary>
    /// <param name="aenderungsAufgabe">Der Wert von <see cref="Aenderung"/>, der vor dem Lesen der Einstellung geholt wurde.</param>
    /// <param name="dauer">Die längste Wartezeit; <see cref="Timeout.InfiniteTimeSpan"/> wartet ohne Ende.</param>
    /// <param name="ct">Ein Token zum Abbrechen des Wartens.</param>
    /// <returns>Eine Aufgabe, deren Ergebnis <see langword="true"/> ist, wenn eine Änderung geweckt hat, und <see langword="false"/>, wenn die Zeit abgelaufen ist.</returns>
    /// <exception cref="OperationCanceledException">Das Warten wurde abgebrochen.</exception>
    public static async Task<bool> Warten(Task aenderungsAufgabe, TimeSpan dauer, CancellationToken ct)
    {
        using var ende = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var uhr = Task.Delay(dauer, ende.Token);
        var fertig = await Task.WhenAny(aenderungsAufgabe, uhr);
        await ende.CancelAsync();
        ct.ThrowIfCancellationRequested();
        return fertig == aenderungsAufgabe;
    }
}
