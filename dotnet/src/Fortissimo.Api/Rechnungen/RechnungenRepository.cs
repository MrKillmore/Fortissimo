using Fortissimo.Api.Common;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Rechnungen;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Rechnungen;

public sealed class RechnungenRepository(FortissimoDbContext db)
{
    public Task<List<Rechnung>> FindAll() =>
        db.Rechnungen.AsNoTracking().Include(r => r.Termin).ToListAsync();

    public Task<Rechnung?> FindById(int id) => db.Rechnungen.SingleOrDefaultAsync(r => r.Id == id);

    /// Die Dateiverknuepfungen dieses Datensatzes gehen mit - die Dateien selbst bleiben
    /// und liegen danach im freien Ablagebereich. Die Datenbank kann das nicht uebernehmen:
    /// `DateianhangVerknuepfung` ist polymorph und hat auf diesen Bezug keinen
    /// Fremdschluessel (Befund D-3). `GenericRepository.Delete` tut dasselbe fuer die sechs
    /// Entitaeten, die ueber das Grundgeruest loeschen.
    public async Task Delete(Rechnung eintrag)
    {
        await db.LoeseDateiverknuepfungen(nameof(Rechnung), eintrag.Id);
        db.Rechnungen.Remove(eintrag);
        await db.SaveChangesAsync();
    }

    public Task<Rechnung?> FindByTerminId(int terminId) => db.Rechnungen.SingleOrDefaultAsync(r => r.TerminId == terminId);

    /// <summary>
    /// Die nächste Rechnungsnummer zu einem Termin: Termin-Id, dann dreistellig die
    /// laufende Nummer der Rechnung zu diesem Termin - „3778001".
    ///
    /// Gezählt wird, was zu diesem Termin schon da ist, nicht was insgesamt existiert.
    /// Heute ist je Termin nur eine Rechnung möglich (`Rechnung_terminId_key`), es kommt
    /// also immer 001 heraus; die Zählung steht trotzdem hier, damit die Nummer stimmt,
    /// sobald die Beschränkung fällt.
    ///
    /// **Dreistellig mit führenden Nullen ist nicht Kosmetik:** Nur so bleibt die Nummer
    /// eindeutig zerlegbar. Ohne Auffüllen ergäben Termin 1234/Rechnung 11 und Termin
    /// 12341/Rechnung 1 beide „123411".
    /// </summary>
    public async Task<string> NaechsteRechnungsnummer(int terminId)
    {
        var bisher = await db.Rechnungen.CountAsync(r => r.TerminId == terminId);
        return $"{terminId}{bisher + 1:D3}";
    }

    public async Task<Rechnung> Create(int terminId, int bruttoCent, int steuersatzProzent, int steuerbetragCent)
    {
        var r = new Rechnung
        {
            TerminId = terminId,
            // Einmal beim Anlegen vergeben und danach nie wieder berührt: Eine
            // Rechnungsnummer muss einmalig und unveränderlich sein (§14 UStG).
            Rechnungsnummer = await NaechsteRechnungsnummer(terminId),
            BruttoCent = bruttoCent,
            SteuersatzProzent = steuersatzProzent,
            SteuerbetragCent = steuerbetragCent,
            CreatedAt = DateTime.UtcNow,
        };
        db.Rechnungen.Add(r);
        await db.SaveChangesAsync();
        return r;
    }

    public async Task<Rechnung> SetzeDateianhang(int id, int dateianhangId)
    {
        var r = await db.Rechnungen.SingleAsync(x => x.Id == id);
        r.DateianhangId = dateianhangId;
        await db.SaveChangesAsync();
        return r;
    }

    // BruttoCent/SteuersatzProzent sind NOT NULL: ein Feld<T>, das nicht gesetzt ist,
    // laesst die Spalte unangetastet; "auf null gesetzt" lehnt bereits die
    // FeldPflicht&lt;T&gt;-Validierung im DTO ab, bevor der Service hier ankommt (siehe
    // UpdateRechnungDto). Zahlungsart ist eine echte Nullable-Spalte und darf geloescht werden.
    /// Gibt `null` zurueck, wenn es die Zeile nicht gibt - **ein** Datenbankzugriff
    /// statt zweier. Bis v3.1.32 pruefte der Dienst vorher mit `FindById`, verwarf das
    /// Ergebnis und liess hier dieselbe Zeile ein zweites Mal laden. `BaseService` haelt
    /// die Regel seit jeher fest ("das Repository meldet ueber null zurueck, dass es die
    /// Entitaet nicht gab"); sechs Update-Pfade ausserhalb davon taten das Gegenteil
    /// (Befund B4).
    public async Task<Rechnung?> Aktualisiere(int id, UpdateRechnungDto dto)
    {
        var r = await db.Rechnungen.SingleOrDefaultAsync(x => x.Id == id);
        if (r is null) return null;

        var neuBerechnen = dto.BruttoCent.Gesetzt || dto.SteuersatzProzent.Gesetzt;
        if (dto.BruttoCent.Gesetzt) r.BruttoCent = dto.BruttoCent.Wert!.Value;
        if (dto.SteuersatzProzent.Gesetzt) r.SteuersatzProzent = dto.SteuersatzProzent.Wert!.Value;
        if (neuBerechnen) r.SteuerbetragCent = Steuer.AusBrutto(r.BruttoCent, r.SteuersatzProzent);

        if (dto.Zahlungsart.Gesetzt) r.Zahlungsart = dto.Zahlungsart.Wert;
        if (dto.Status is { Gesetzt: true, Wert: not null }) r.Status = dto.Status.Wert.Value;

        await db.SaveChangesAsync();
        return r;
    }
}
