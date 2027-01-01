using System.Collections.Concurrent;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Zeitplan;

/// <summary>
/// Führt einen Lauf aus und hält sein Ergebnis fest. Der Zeitplan-Dienst und der Knopf „Jetzt ausführen“ benutzen ihn beide.
/// </summary>
/// <remarks>
/// Jeder Lauf bekommt seinen eigenen Scope. Fehler werden geloggt und stoppen nichts. Je Schlüssel läuft
/// höchstens ein Lauf gleichzeitig, damit Takt und Knopf sich nicht überschneiden.
/// </remarks>
/// <param name="scopes">Erzeugt den Scope eines Laufs.</param>
/// <param name="registrierungen">Alle registrierten Läufe.</param>
/// <param name="logger">Das Anwendungslog.</param>
public sealed class ZeitplanLaeufer(IServiceScopeFactory scopes, IEnumerable<ZeitplanRegistrierung> registrierungen, ILogger<ZeitplanLaeufer> logger)
{
    private const int MeldungLaenge = 1000;

    private readonly ConcurrentDictionary<string, bool> laufende = new();

    /// <summary>Gibt an, ob der Lauf gerade ausgeführt wird.</summary>
    /// <param name="schluessel">Die Kennung des Laufs.</param>
    /// <returns><see langword="true"/>, wenn der Lauf gerade ausgeführt wird; andernfalls <see langword="false"/>.</returns>
    public bool Laeuft(string schluessel) => laufende.ContainsKey(schluessel);

    /// <summary>Führt den Lauf einmal aus und trägt das Ergebnis ein.</summary>
    /// <param name="schluessel">Die Kennung des Laufs.</param>
    /// <param name="ct">Ein Token zum Abbrechen.</param>
    /// <returns>
    /// Eine Aufgabe, deren Ergebnis das Ergebnis des Laufs ist, oder <see langword="null"/>, wenn der Lauf schon läuft.
    /// </returns>
    /// <exception cref="OperationCanceledException">Der Lauf wurde abgebrochen.</exception>
    public async Task<LaufErgebnis?> Laufen(string schluessel, CancellationToken ct)
    {
        var registrierung = registrierungen.Single(r => r.Schluessel == schluessel);
        if (!laufende.TryAdd(schluessel, true)) return null;
        try
        {
            using var scope = scopes.CreateScope();
            var ergebnis = await Ausfuehren(scope.ServiceProvider, registrierung, ct);
            await Eintragen(scope.ServiceProvider, schluessel, ergebnis);
            return ergebnis;
        }
        finally
        {
            laufende.TryRemove(schluessel, out _);
        }
    }

    private async Task<LaufErgebnis> Ausfuehren(IServiceProvider dienste, ZeitplanRegistrierung registrierung, CancellationToken ct)
    {
        try
        {
            return await ((IZeitplanAufgabe)dienste.GetRequiredService(registrierung.Aufgabe)).Ausfuehren(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Zeitgesteuerte Aufgabe {Name} ist abgebrochen", registrierung.Schluessel);
            return LaufErgebnis.Fehler(ex.Message);
        }
    }

    private async Task Eintragen(IServiceProvider dienste, string schluessel, LaufErgebnis ergebnis)
    {
        try
        {
            var db = dienste.GetRequiredService<FortissimoDbContext>();
            var zeile = await db.Zeitplaneinstellungen.SingleOrDefaultAsync(e => e.Schluessel == schluessel);
            if (zeile is null)
            {
                zeile = new Zeitplaneinstellung { Schluessel = schluessel };
                db.Zeitplaneinstellungen.Add(zeile);
            }
            zeile.LetzterLauf = DateTime.UtcNow;
            zeile.LetzterLaufErfolgreich = ergebnis.Erfolg;
            zeile.LetzteMeldung = ergebnis.Meldung.Length > MeldungLaenge ? ergebnis.Meldung[..MeldungLaenge] : ergebnis.Meldung;
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            // Das Ergebnis nicht festhalten zu koennen darf den Lauf nicht nachtraeglich zum Fehler machen.
            logger.LogError(ex, "Das Ergebnis des Laufs {Name} konnte nicht gespeichert werden", schluessel);
        }
    }
}
