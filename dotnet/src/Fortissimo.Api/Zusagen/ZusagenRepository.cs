using Fortissimo.Api.Common;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Zusagen;

public sealed class ZusagenRepository(FortissimoDbContext db)
{
    public Task<List<TerminZusage>> FindAllForTermin(int terminId) =>
        db.TerminZusagen.AsNoTracking().Where(z => z.TerminId == terminId).ToListAsync();

    public Task<Mitglied?> FindMitgliedById(int mitgliedId) => db.Mitglieder.AsNoTracking().SingleOrDefaultAsync(m => m.Id == mitgliedId);

    /// Alle Zusagen eines Mitglieds mit Termin und Terminart, juengste zuerst.
    public Task<List<TerminZusage>> FindAllForMitglied(int mitgliedId) =>
        db.TerminZusagen.AsNoTracking().Where(z => z.MitgliedId == mitgliedId)
            .Include(z => z.Termin).ThenInclude(t => t.Terminart)
            .OrderByDescending(z => z.Termin.Datum)
            .ToListAsync();

    public Task<List<int>> FindAnwesenheitTerminIds(int mitgliedId) =>
        db.TerminAnwesenheiten.AsNoTracking().Where(a => a.MitgliedId == mitgliedId).Select(a => a.TerminId).ToListAsync();

    public Task<TerminZusage?> FindById(int id) => db.TerminZusagen.SingleOrDefaultAsync(z => z.Id == id);

    public Task<Termin?> FindTerminById(int terminId) => db.Termine.AsNoTracking().SingleOrDefaultAsync(t => t.Id == terminId);

    /// Mitglieder, fuer die Zusagesaetze erzeugt werden duerfen.
    ///
    /// Ausgetretene bleiben aussen vor - sonst mahnt der Verein Leute, die nicht mehr
    /// dabei sind. Ein Austritt, der erst in der Zukunft liegt, schliesst nicht aus: bis
    /// dahin gehoert das Mitglied noch dazu.
    ///
    /// "heute" wird ausdruecklich in Europe/Berlin bestimmt, NICHT ueber
    /// `DateTime.UtcNow.Date`: zwischen Mitternacht und 1-2 Uhr Berliner Zeit liegt ein
    /// reines UTC-Datum noch auf dem Vortag, und ein Mitglied mit Austrittsdatum
    /// "gestern" waere in genau diesem Fenster faelschlich noch Kandidat. Gilt fuer
    /// jeden "ab heute"-Filter.
    ///
    /// `jetztUtc` als Parameter macht die Berlin-Umrechnung an einem festen Zeitpunkt
    /// testbar, ohne von der Uhrzeit des Testlaufs abzuhaengen.
    public async Task<List<int>> FindKandidatenIds(bool nurSpielterminteilnehmer, DateTime? jetztUtc = null)
    {
        var heute = Zeitzone.HeuteAlsUtcMitternacht(jetztUtc ?? DateTime.UtcNow);
        var q = db.Mitglieder.AsNoTracking().Where(m => m.Austrittsdatum == null || m.Austrittsdatum >= heute);
        if (nurSpielterminteilnehmer) q = q.Where(m => m.NimmtAnSpielterminenTeil);
        return await q.OrderBy(m => m.Id).Select(m => m.Id).ToListAsync();
    }

    /// Legt fehlende Zusagesaetze an und liefert, wie viele es tatsaechlich wurden.
    ///
    /// Ein rohes, mehrzeiliges `INSERT ... ON CONFLICT DO NOTHING` statt
    /// EF-Change-Tracking, damit die Datenbank selbst ueber den Eindeutigkeitsindex auf
    /// (terminId, mitgliedId) entscheidet - eine Pruefung davor liesse sich zwischen
    /// Lesen und Schreiben ueberholen, wenn zwei Leute den Knopf gleichzeitig druecken.
    /// Die `uuid`-Spalte traegt keinen DB-Default und wird deshalb hier je Zeile
    /// erzeugt; `status` behaelt seinen DB-Default (OFFEN).
    public async Task<int> CreateManyZusagen(int terminId, List<int> mitgliedIds)
    {
        if (mitgliedIds.Count == 0) return 0;

        var sql = new System.Text.StringBuilder("INSERT INTO \"TerminZusage\" (\"terminId\", \"mitgliedId\", \"uuid\") VALUES ");
        var parameter = new List<object>();
        for (var i = 0; i < mitgliedIds.Count; i++)
        {
            if (i > 0) sql.Append(", ");
            sql.Append($"({{{parameter.Count}}}, {{{parameter.Count + 1}}}, {{{parameter.Count + 2}}})");
            parameter.Add(terminId);
            parameter.Add(mitgliedIds[i]);
            parameter.Add(Guid.NewGuid().ToString());
        }
        sql.Append(" ON CONFLICT (\"terminId\", \"mitgliedId\") DO NOTHING");

        return await db.Database.ExecuteSqlRawAsync(sql.ToString(), parameter.ToArray());
    }

    public async Task<TerminZusage> Create(int terminId, int mitgliedId)
    {
        var z = new TerminZusage { TerminId = terminId, MitgliedId = mitgliedId, Uuid = Guid.NewGuid().ToString() };
        db.TerminZusagen.Add(z);
        await db.SaveChangesAsync();
        return z;
    }

    /// Gibt `null` zurueck, wenn es die Zeile nicht gibt - **ein** Datenbankzugriff
    /// statt zweier. Bis v3.1.32 pruefte der Dienst vorher mit `FindById`, verwarf das
    /// Ergebnis und liess hier dieselbe Zeile ein zweites Mal laden. `BaseService` haelt
    /// die Regel seit jeher fest ("das Repository meldet ueber null zurueck, dass es die
    /// Entitaet nicht gab"); sechs Update-Pfade ausserhalb davon taten das Gegenteil
    /// (Befund B4).
    public async Task<TerminZusage?> Update(int id, ZusageStatus status)
    {
        var z = await db.TerminZusagen.SingleOrDefaultAsync(x => x.Id == id);
        if (z is null) return null;
        z.Status = status;
        await db.SaveChangesAsync();
        return z;
    }

    /// Die Erinnerungen nimmt seit v3.1.29 die Datenbank mit
    /// (`ZusageErinnerung_terminZusageId_fkey` steht auf CASCADE, Begruendung dort).
    ///
    /// Vorher raeumte diese Methode sie von Hand weg, in einer Transaktionsklammer - und
    /// bis zum 2026-09-16 tat sie es GAR NICHT, was produktiv 500er ausloeste, sobald die
    /// naechtliche Erinnerungsautomatik einmal gelaufen war. Genau diese Art Fehler kann
    /// jetzt nicht wiederkehren: Die Regel steht nicht mehr in einer Methode, die man
    /// uebersehen kann, sondern im Schema.
    public Task Delete(int id) =>
        db.TerminZusagen.Where(z => z.Id == id).ExecuteDeleteAsync();

    /// Wie `Delete`, nur fuer alle Zusagen eines Termins - die Erinnerungen nimmt die
    /// Datenbank mit. Der Rueckgabewert bleibt die Zahl der geloeschten ZUSAGEN; die
    /// Oberflaeche meldet "n Zusagen entfernt", nicht die Zahl der Nebenzeilen.
    public Task<int> DeleteAllForTermin(int terminId) =>
        db.TerminZusagen.Where(z => z.TerminId == terminId).ExecuteDeleteAsync();
}
