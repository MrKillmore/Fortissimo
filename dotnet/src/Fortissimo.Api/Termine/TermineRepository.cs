using Fortissimo.Api.Common;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Terminarten;
using Fortissimo.Shared.Termine;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Termine;

/// Ein Zusage-Eintrag, auf das reduziert, was die Besetzungsuebersicht zaehlt.
public sealed record BesetzungRohzeile(int InstrumententypId, int Stimme, ZusageStatus Status,
    /// Ob das Mitglied zu diesem Termin tatsaechlich da war. **Unabhaengig vom Status**:
    /// Wer zugesagt hat und nicht kam, zaehlt weiterhin als Zusage - die Gegenueber-
    /// stellung der beiden Zahlen ist der Zweck der Spalte.
    bool Anwesend);

/// Instrumententyp-Kopfdaten fuer die Beschriftung und die Reihenfolge der Zeilen.
public sealed record InstrumententypKopf(int Id, string Wert, int Sortierung);

public sealed class TermineRepository(FortissimoDbContext db)
{
    public Task<List<Termin>> FindAll() =>
        db.Termine.AsNoTracking()
            .Include(t => t.TerminMindestbesetzung)
            .Include(t => t.Spielauftrag)
            .Include(t => t.Rechnung)
            .OrderByDescending(t => t.Datum)
            .ToListAsync();

    /// Termine eines Jahres, chronologisch aufsteigend fuer die Monats-Agenda.
    ///
    /// Die Grenzen sind UTC-Mitternacht, weil die Datumsfelder aus einem
    /// `&lt;input type="date"&gt;` ebenso in der DB stehen. Eine Berechnung in
    /// Server-Lokalzeit verschoebe den 1. Januar und liesse den Silvestertermin ins
    /// falsche Jahr rutschen.
    public Task<List<Termin>> FindByJahr(int jahr)
    {
        var ab = new DateTime(jahr, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var bis = new DateTime(jahr + 1, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        return db.Termine.AsNoTracking()
            .Where(t => t.Datum >= ab && t.Datum < bis)
            .Include(t => t.TerminMindestbesetzung)
            .Include(t => t.TerminZusage)
            .OrderBy(t => t.Datum)
            .ToListAsync();
    }

    /// Die Jahre, fuer die ueberhaupt Termine vorliegen - fuer die Auswahlbox.
    public async Task<List<int>> FindJahre()
    {
        var daten = await db.Termine.AsNoTracking().Select(t => t.Datum).ToListAsync();
        return daten.Select(d => d.Year).Distinct().OrderByDescending(j => j).ToList();
    }

    public Task<Termin?> FindById(int id) =>
        db.Termine.AsNoTracking().Include(t => t.TerminMindestbesetzung).SingleOrDefaultAsync(t => t.Id == id);

    /// Der Termin samt Terminart und deren Vortragsart - fuer die Besetzungsuebersicht, die
    /// beides braucht (die Id zum Zaehlen, den Namen zum Anzeigen).
    public Task<Termin?> FindByIdMitTerminart(int id) =>
        db.Termine.AsNoTracking()
            .Include(t => t.TerminMindestbesetzung)
            .Include(t => t.Terminart).ThenInclude(a => a.Vortragsart)
            .SingleOrDefaultAsync(t => t.Id == id);

    /// Eine Zeile je Mitglied, das fuer `vortragsartId` eine Instrumentenzuordnung hat UND zu
    /// `terminId` einen Zusage-Eintrag - der Verschnitt aus beidem. Ein innerer Verbund,
    /// nicht `Include`: Wer nicht eingeladen ist, traegt keinen Zusage-Eintrag und gehoert
    /// damit in keine der drei Spalten.
    ///
    /// Der eindeutige Index auf (mitgliedId, vortragsartId) sorgt dafuer, dass ein Mitglied je
    /// Vortragsart hoechstens EINE Zuordnung hat - eine Person kann hier also nicht doppelt
    /// gezaehlt werden.
    ///
    /// **Die Anwesenheit steht in einer EIGENEN Tabelle** (`TerminAnwesenheiten`), nicht als
    /// Merkmal an der Zusage - wer erscheint, ist nicht dasselbe wie wer zusagt, und genau
    /// darum geht es in der Spalte. Sie wird deshalb getrennt geholt und hier zusammen-
    /// gefuehrt: eine zweite, winzige Abfrage (eine Id-Liste je Termin) statt eines
    /// korrelierten Unterausdrucks je Zeile.
    public async Task<List<BesetzungRohzeile>> FindBesetzung(int terminId, int vortragsartId)
    {
        var anwesende = await db.TerminAnwesenheiten.AsNoTracking()
            .Where(a => a.TerminId == terminId)
            .Select(a => a.MitgliedId)
            .ToListAsync();

        var zeilen = await db.Instrumentenzuordnungen.AsNoTracking()
            .Where(z => z.VortragsartId == vortragsartId)
            .Join(db.TerminZusagen.AsNoTracking().Where(zu => zu.TerminId == terminId),
                z => z.MitgliedId, zu => zu.MitgliedId,
                (z, zu) => new { z.InstrumententypId, z.Stimme, zu.Status, zu.MitgliedId })
            .ToListAsync();

        var anwesendeMenge = anwesende.ToHashSet();
        return [.. zeilen.Select(z => new BesetzungRohzeile(
            z.InstrumententypId, z.Stimme, z.Status, anwesendeMenge.Contains(z.MitgliedId)))];
    }

    /// Id, Name und Sortierung aller Instrumententypen - auch der abgeschalteten. Die
    /// Besetzungsuebersicht muss auch eine Zeile benennen koennen, deren Typ inzwischen
    /// abgeschaltet wurde; die Mindestbesetzung steht ja trotzdem noch am Termin.
    public Task<List<InstrumententypKopf>> FindInstrumententypen() =>
        db.Instrumententypen.AsNoTracking()
            .Select(i => new InstrumententypKopf(i.Id, i.Wert, i.Sortierung))
            .ToListAsync();

    public Task<Terminart?> FindTerminartById(int terminartId) =>
        db.Terminarten.AsNoTracking().Include(t => t.TerminartMindestbesetzung).SingleOrDefaultAsync(t => t.Id == terminartId);

    public async Task<Termin> Create(CreateTerminDto dto, List<MindestbesetzungSchreibDto> mindestbesetzung, int? preisCent,
        string? kundeName = null)
    {
        var t = new Termin
        {
            Bezeichnung = dto.Bezeichnung, Datum = dto.Datum!.Value, TerminartId = dto.TerminartId!.Value,
            KundeId = dto.KundeId, KundeName = kundeName, PreisCent = preisCent, OeffentlichSichtbar = dto.OeffentlichSichtbar ?? false,
            Auftrittsort = dto.Auftrittsort, AuftrittsortUhrzeit = dto.AuftrittsortUhrzeit,
            Treffpunkt = dto.Treffpunkt, TreffpunktUhrzeit = dto.TreffpunktUhrzeit,
            DauerGesamtMinuten = dto.DauerGesamtMinuten, DauerAuftrittMinuten = dto.DauerAuftrittMinuten,
            Ablaufplan = dto.Ablaufplan, ZusageAblaufdatum = dto.ZusageAblaufdatum,
        };
        foreach (var z in mindestbesetzung)
            t.TerminMindestbesetzung.Add(new TerminMindestbesetzung { InstrumententypId = z.InstrumententypId, Stimme = z.Stimme, Anzahl = z.Anzahl });
        db.Termine.Add(t);
        await db.SaveChangesAsync();
        return (await FindById(t.Id))!;
    }

    /// Gibt `null` zurueck, wenn es die Zeile nicht gibt - **ein** Datenbankzugriff
    /// statt zweier. Bis v3.1.32 pruefte der Dienst vorher mit `FindById`, verwarf das
    /// Ergebnis und liess hier dieselbe Zeile ein zweites Mal laden. `BaseService` haelt
    /// die Regel seit jeher fest ("das Repository meldet ueber null zurueck, dass es die
    /// Entitaet nicht gab"); sechs Update-Pfade ausserhalb davon taten das Gegenteil
    /// (Befund B4).
    public async Task<Termin?> Update(int id, UpdateTerminDto dto)
    {
        var t = await db.Termine.Include(x => x.TerminMindestbesetzung).SingleOrDefaultAsync(x => x.Id == id);
        if (t is null) return null;
        if (dto.Bezeichnung.Gesetzt) t.Bezeichnung = dto.Bezeichnung.Wert!; // FeldMindestlaenge garantiert: nicht null
        if (dto.Datum is { Gesetzt: true, Wert: not null }) t.Datum = dto.Datum.Wert.Value;
        if (dto.TerminartId is { Gesetzt: true, Wert: not null }) t.TerminartId = dto.TerminartId.Wert.Value;
        if (dto.KundeId.Gesetzt) t.KundeId = dto.KundeId.Wert;
        // Der gespeicherte Name eines gelöschten Kunden gilt nur, solange kein neuer zugeordnet ist.
        if (dto.KundeId is { Gesetzt: true, Wert: not null }) t.KundeName = null;
        if (dto.PreisCent.Gesetzt) t.PreisCent = dto.PreisCent.Wert;
        if (dto.Status is { Gesetzt: true, Wert: not null }) t.Status = dto.Status.Wert.Value;
        if (dto.OeffentlichSichtbar is { Gesetzt: true, Wert: not null }) t.OeffentlichSichtbar = dto.OeffentlichSichtbar.Wert.Value;
        if (dto.Auftrittsort.Gesetzt) t.Auftrittsort = dto.Auftrittsort.Wert;
        if (dto.AuftrittsortUhrzeit.Gesetzt) t.AuftrittsortUhrzeit = dto.AuftrittsortUhrzeit.Wert;
        if (dto.Treffpunkt.Gesetzt) t.Treffpunkt = dto.Treffpunkt.Wert;
        if (dto.TreffpunktUhrzeit.Gesetzt) t.TreffpunktUhrzeit = dto.TreffpunktUhrzeit.Wert;
        if (dto.DauerGesamtMinuten.Gesetzt) t.DauerGesamtMinuten = dto.DauerGesamtMinuten.Wert;
        if (dto.DauerAuftrittMinuten.Gesetzt) t.DauerAuftrittMinuten = dto.DauerAuftrittMinuten.Wert;
        if (dto.Ablaufplan.Gesetzt) t.Ablaufplan = dto.Ablaufplan.Wert;
        if (dto.ZusageAblaufdatum.Gesetzt) t.ZusageAblaufdatum = dto.ZusageAblaufdatum.Wert;
        if (dto.Mindestbesetzung is { Gesetzt: true, Wert: not null })
        {
            db.TerminMindestbesetzungen.RemoveRange(t.TerminMindestbesetzung);
            t.TerminMindestbesetzung.Clear();
            foreach (var z in dto.Mindestbesetzung.Wert)
                t.TerminMindestbesetzung.Add(new TerminMindestbesetzung { InstrumententypId = z.InstrumententypId, Stimme = z.Stimme, Anzahl = z.Anzahl });
        }
        await db.SaveChangesAsync();
        return (await FindById(id))!;
    }

    public Task<List<int>> FindAnwesendeMitgliedIds(int terminId) =>
        db.TerminAnwesenheiten.AsNoTracking().Where(a => a.TerminId == terminId).Select(a => a.MitgliedId).ToListAsync();

    /// Loeschen und Neuanlegen muessen zusammen gelten, sonst stuende der Termin fuer
    /// einen Moment ohne jede Anwesenheit da.
    public async Task SetAnwesenheit(int terminId, List<int> mitgliedIds)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.TerminAnwesenheiten.Where(a => a.TerminId == terminId).ExecuteDeleteAsync();
        if (mitgliedIds.Count > 0)
            db.TerminAnwesenheiten.AddRange(mitgliedIds.Select(m => new TerminAnwesenheit { TerminId = terminId, MitgliedId = m }));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    /// Setzt oder loescht die Anwesenheit EINES Mitglieds, ohne die uebrigen Eintraege
    /// des Termins anzufassen - fuer die Bearbeitung aus der Zusagenliste eines
    /// Mitglieds heraus. Kein `BeginTransactionAsync`: je ein einzelnes, atomares
    /// Statement, und `ON CONFLICT DO NOTHING` deckt "gibt es schon" ab.
    public async Task SetEinzelAnwesenheit(int terminId, int mitgliedId, bool anwesend)
    {
        if (anwesend)
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO \"TerminAnwesenheit\" (\"terminId\", \"mitgliedId\") VALUES ({terminId}, {mitgliedId}) ON CONFLICT (\"terminId\", \"mitgliedId\") DO NOTHING");
        else
            await db.TerminAnwesenheiten.Where(a => a.TerminId == terminId && a.MitgliedId == mitgliedId).ExecuteDeleteAsync();
    }
}
