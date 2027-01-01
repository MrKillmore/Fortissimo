using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Nachrichten;

/// Was zum Anlegen einer Nachricht gebraucht wird - entkoppelt vom Schreib-DTO, damit die
/// Absender-Id (aus dem Token, nicht dem Anfragerumpf) nicht durch das DTO laufen muss.
public sealed record NachrichtSchreibDaten(string Betreff, string Text, NachrichtKanal[] Kanaele, int? ErstelltVonUserId, List<int> EmpfaengerMitgliedIds);

public sealed class NachrichtenRepository(FortissimoDbContext db)
{
    public Task<List<Nachricht>> FindAll() =>
        db.Nachrichten.AsNoTracking()
            .Include(n => n.NachrichtEmpfaenger)
            .Include(n => n.NachrichtZustellung)
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync();

    public Task<Nachricht?> FindById(int id) =>
        db.Nachrichten.AsNoTracking()
            .Include(n => n.NachrichtEmpfaenger)
            .Include(n => n.NachrichtZustellung.OrderBy(z => z.Id))
            .SingleOrDefaultAsync(n => n.Id == id);

    public async Task<Nachricht> Create(NachrichtSchreibDaten daten)
    {
        var n = new Nachricht { Betreff = daten.Betreff, Text = daten.Text, Kanaele = daten.Kanaele, ErstelltVonUserId = daten.ErstelltVonUserId };
        foreach (var mitgliedId in daten.EmpfaengerMitgliedIds)
            n.NachrichtEmpfaenger.Add(new NachrichtEmpfaenger { MitgliedId = mitgliedId });
        db.Nachrichten.Add(n);
        await db.SaveChangesAsync();
        return (await FindById(n.Id))!;
    }

    /// Entfernt alle Nachrichten, die vor dem Stichtag entstanden sind, samt Empfaengerliste
    /// und Zustellprotokoll. Liefert die Zahl der Nachrichten.
    ///
    /// Empfaengerliste und Zustellprotokoll nimmt seit v3.1.29 die Datenbank mit (beide
    /// Fremdschluessel stehen auf CASCADE, Begruendung an den Konfigurationen). Vorher
    /// raeumte diese Methode sie von Hand weg, in einer Transaktionsklammer gegen den
    /// Zwischenzustand "Zustellungen schon weg, Nachricht noch da". Ein einziger Befehl
    /// ist von sich aus unteilbar (Befund D-1).
    public Task<int> LoescheAelterAls(DateTime stichtag) =>
        db.Nachrichten.Where(n => n.CreatedAt < stichtag).ExecuteDeleteAsync();
}
