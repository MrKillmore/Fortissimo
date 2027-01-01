using Fortissimo.Api.Common;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Einzelproben;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Einzelproben;

public sealed class EinzelprobenRepository(FortissimoDbContext db)
{
    public Task<List<Einzelprobe>> FindAllForProbenreihe(int probenreiheId) =>
        db.Einzelproben.AsNoTracking().Where(e => e.ProbenreiheId == probenreiheId).OrderByDescending(e => e.Datum).ToListAsync();

    public Task<Einzelprobe?> FindById(int id) => db.Einzelproben.SingleOrDefaultAsync(e => e.Id == id);

    public async Task<Einzelprobe> Create(int probenreiheId, CreateEinzelprobeDto dto)
    {
        var e = new Einzelprobe
        {
            ProbenreiheId = probenreiheId, Datum = dto.Datum!.Value, Status = dto.Status ?? EinzelprobeStatus.STATTFINDEND,
            AbweichenderProbenort = dto.AbweichenderProbenort, SonderausruestungsHinweis = dto.SonderausruestungsHinweis,
            Probenplan = dto.Probenplan,
        };
        db.Einzelproben.Add(e);
        await db.SaveChangesAsync();
        return e;
    }

    /// Gibt `null` zurueck, wenn es die Zeile nicht gibt - **ein** Datenbankzugriff
    /// statt zweier. Bis v3.1.32 pruefte der Dienst vorher mit `FindById`, verwarf das
    /// Ergebnis und liess hier dieselbe Zeile ein zweites Mal laden. `BaseService` haelt
    /// die Regel seit jeher fest ("das Repository meldet ueber null zurueck, dass es die
    /// Entitaet nicht gab"); sechs Update-Pfade ausserhalb davon taten das Gegenteil
    /// (Befund B4).
    public async Task<Einzelprobe?> Update(int id, UpdateEinzelprobeDto dto)
    {
        var e = await db.Einzelproben.SingleOrDefaultAsync(x => x.Id == id);
        if (e is null) return null;
        if (dto.Datum is { Gesetzt: true, Wert: not null }) e.Datum = dto.Datum.Wert.Value;
        if (dto.Status is { Gesetzt: true, Wert: not null }) e.Status = dto.Status.Wert.Value;
        if (dto.AbweichenderProbenort.Gesetzt) e.AbweichenderProbenort = dto.AbweichenderProbenort.Wert;
        if (dto.SonderausruestungsHinweis.Gesetzt) e.SonderausruestungsHinweis = dto.SonderausruestungsHinweis.Wert;
        if (dto.Probenplan.Gesetzt) e.Probenplan = dto.Probenplan.Wert;
        await db.SaveChangesAsync();
        return e;
    }

    /// Die Anwesenheitszeilen nimmt seit v3.1.29 die Datenbank mit
    /// (`ProbenAnwesenheit_einzelprobeId_fkey` steht auf CASCADE). Vorher raeumte diese
    /// Methode sie von Hand weg - mit einer Transaktionsklammer, damit nicht die
    /// Anwesenheit verschwand und die Probe stehen blieb. Beides ist jetzt ein einziger
    /// Befehl und damit von sich aus unteilbar (Befund D-1).
    /// Die Dateiverknuepfungen dieses Datensatzes gehen mit - die Dateien selbst bleiben
    /// und liegen danach im freien Ablagebereich. Die Datenbank kann das nicht uebernehmen:
    /// `DateianhangVerknuepfung` ist polymorph und hat auf diesen Bezug keinen
    /// Fremdschluessel (Befund D-3). `GenericRepository.Delete` tut dasselbe fuer die sechs
    /// Entitaeten, die ueber das Grundgeruest loeschen.
    public async Task Delete(int id)
    {
        // Die Klammer ist hier noetig, anders als bei Rechnung und Spielauftrag: Das
        // Loeschen der Probe laeuft ueber `ExecuteDelete` und ist damit ein ZWEITER Befehl
        // neben dem `SaveChanges`, das die vorgemerkten Verknuepfungen wegraeumt.
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LoeseDateiverknuepfungen(nameof(Einzelprobe), id);
        await db.SaveChangesAsync();
        await db.Einzelproben.Where(e => e.Id == id).ExecuteDeleteAsync();
        await tx.CommitAsync();
    }

    public Task<List<int>> FindAnwesendeMitgliedIds(int einzelprobeId) =>
        db.ProbenAnwesenheiten.AsNoTracking().Where(p => p.EinzelprobeId == einzelprobeId).Select(p => p.MitgliedId).ToListAsync();

    /// Loeschen und Neuanlegen in einer Transaktion, damit die Anwesenheit nie leer
    /// stehen bleibt - dieselbe Ueberlegung wie bei TermineRepository.SetAnwesenheit.
    public async Task SetAnwesenheit(int einzelprobeId, List<int> mitgliedIds)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.ProbenAnwesenheiten.Where(p => p.EinzelprobeId == einzelprobeId).ExecuteDeleteAsync();
        if (mitgliedIds.Count > 0)
            db.ProbenAnwesenheiten.AddRange(mitgliedIds.Select(m => new ProbenAnwesenheit { EinzelprobeId = einzelprobeId, MitgliedId = m }));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
}
