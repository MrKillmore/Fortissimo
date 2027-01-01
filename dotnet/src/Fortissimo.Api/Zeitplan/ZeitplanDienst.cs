using Cronos;
using Fortissimo.Api.Common;

namespace Fortissimo.Api.Zeitplan;

/// <summary>
/// Treibt alle registrierten Läufe: Jeder wartet bis zu seinem nächsten Termin, liest dazu bei jedem Durchlauf den
/// wirksamen Stand aus der Datenbank und wacht bei einer Änderung sofort auf.
/// </summary>
/// <remarks>
/// Fehler eines Laufs stoppen den Zeitplan nicht (siehe <see cref="ZeitplanLaeufer"/>). Kein Locking zwischen
/// Instanzen: Es läuft genau eine.
/// </remarks>
/// <param name="scopes">Erzeugt den Scope zum Lesen der Einstellung.</param>
/// <param name="registrierungen">Alle registrierten Läufe.</param>
/// <param name="signal">Meldet Änderungen an den Einstellungen.</param>
/// <param name="laeufer">Führt die Läufe aus.</param>
/// <param name="logger">Das Anwendungslog.</param>
public sealed class ZeitplanDienst(
    IServiceScopeFactory scopes, IEnumerable<ZeitplanRegistrierung> registrierungen, ZeitplanSignal signal,
    ZeitplanLaeufer laeufer, ILogger<ZeitplanDienst> logger) : BackgroundService
{
    /// <summary>
    /// Die längste Wartezeit am Stück. <c>Task.Delay</c> verträgt höchstens rund 24,8 Tage; ein monatlicher
    /// Lauf wartet bis zu 31. Danach wird neu gerechnet, gelaufen wird erst am Termin.
    /// </summary>
    internal static readonly TimeSpan MaximaleWartezeit = TimeSpan.FromHours(12);

    private static readonly TimeSpan WartenNachFehler = TimeSpan.FromMinutes(1);

    /// <summary>Berechnet den nächsten Lauf zu einem Cron-Ausdruck in Europe/Berlin.</summary>
    /// <param name="cron">Der Cron-Ausdruck.</param>
    /// <param name="jetztUtc">Der Zeitpunkt, nach dem der Lauf liegen muss.</param>
    /// <returns>Der Zeitpunkt des nächsten Laufs in UTC.</returns>
    /// <exception cref="InvalidOperationException">Der Ausdruck hat keinen nächsten Lauf.</exception>
    public static DateTime NaechsterLauf(string cron, DateTime jetztUtc) =>
        CronExpression.Parse(cron).GetNextOccurrence(jetztUtc, Zeitzone.Berlin) ?? throw new InvalidOperationException($"Cron '{cron}' hat keinen nächsten Lauf");

    /// <summary>Bestimmt, wie lange gewartet wird und ob danach gelaufen werden darf.</summary>
    /// <param name="naechster">Der Zeitpunkt des nächsten Laufs.</param>
    /// <param name="jetzt">Der aktuelle Zeitpunkt.</param>
    /// <returns>Die Wartezeit (nie negativ, höchstens <see cref="MaximaleWartezeit"/>) und ob danach der Termin erreicht ist.</returns>
    internal static (TimeSpan Dauer, bool DanachFaellig) Wartezeit(DateTime naechster, DateTime jetzt)
    {
        var bis = naechster - jetzt;
        if (bis < TimeSpan.Zero) bis = TimeSpan.Zero;
        return bis > MaximaleWartezeit ? (MaximaleWartezeit, false) : (bis, true);
    }

    /// <inheritdoc/>
    protected override Task ExecuteAsync(CancellationToken ct) =>
        Task.WhenAll(registrierungen.Select(r => Schleife(r.Schluessel, ct)));

    private async Task Schleife(string schluessel, CancellationToken ct)
    {
        var nichtVor = DateTime.MinValue;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                nichtVor = await Durchlauf(schluessel, nichtVor, ct);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Der Zeitplan von {Name} konnte nicht gelesen werden", schluessel);
                try { await Task.Delay(WartenNachFehler, ct); } catch (OperationCanceledException) { return; }
            }
        }
    }

    /// <summary>Ein Durchlauf der Schleife; liefert den Termin, der als nächstes nicht mehr gelten darf (Schutz vor Doppelläufen).</summary>
    private async Task<DateTime> Durchlauf(string schluessel, DateTime nichtVor, CancellationToken ct)
    {
        // Vor dem Lesen holen: Eine Aenderung zwischen Lesen und Warten geht sonst verloren.
        var aenderung = signal.Aenderung;
        var (aktiv, takt) = await Wirksam(schluessel);
        if (!aktiv)
        {
            await ZeitplanSignal.Warten(aenderung, Timeout.InfiniteTimeSpan, ct);
            return nichtVor;
        }

        var jetzt = DateTime.UtcNow;
        var naechster = NaechsterLauf(takt.ZuCron(), jetzt > nichtVor ? jetzt : nichtVor);
        var (dauer, faellig) = Wartezeit(naechster, jetzt);
        if (await ZeitplanSignal.Warten(aenderung, dauer, ct) || !faellig) return nichtVor;

        await laeufer.Laufen(schluessel, ct);
        return naechster;
    }

    private async Task<(bool Aktiv, Fortissimo.Shared.Zeitplaene.Takt Takt)> Wirksam(string schluessel)
    {
        using var scope = scopes.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ZeitplanService>().Wirksam(schluessel);
    }
}
