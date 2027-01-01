using Fortissimo.Api.Common;
using Fortissimo.Api.Protokoll;
using Fortissimo.Api.Storage;
using Fortissimo.Data;
using Fortissimo.Shared;
using Fortissimo.Shared.Termine;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Termine;

/// <summary>
/// Löscht einen Termin samt seiner abhängigen Daten und sagt vorher, was dabei verschwindet.
/// </summary>
/// <remarks>
/// <para>
/// Gedacht für Korrekturen: ein falsch oder doppelt erfasster Termin, der früh auffällt. Gesperrt ist das
/// Löschen, sobald eine Rechnung am Termin hängt oder er abgeschlossen ist (siehe
/// <see cref="TerminPruefregeln.LoeschSperrgrund"/>).
/// </para>
/// <para>
/// Mit dem Termin gehen: Zusagen (samt Erinnerungsvermerken), Anwesenheiten, Mindestbesetzung, ein vorhandener
/// Spielauftrag mit seiner Datei und alle Dateien, die ausschließlich an diesem Termin hängen. Dateien, die auch
/// an anderen Datensätzen hängen, bleiben dort erhalten; nur die Verknüpfung zu diesem Termin entfällt.
/// </para>
/// <para>
/// Alle Datenbankschritte laufen in einer Transaktion. Die Ablage (MinIO) kennt sie nicht und wird deshalb erst
/// danach angefasst: Der schlimmste Fall ist eine unsichtbare Datei in der Ablage, nie ein halb gelöschter Termin.
/// </para>
/// </remarks>
/// <param name="db">Der Datenbankkontext.</param>
/// <param name="storage">Die Dateiablage.</param>
/// <param name="protokoll">Das Ereignisprotokoll.</param>
public sealed class TerminLoeschService(FortissimoDbContext db, IStorage storage, IProtokoll protokoll)
{
    private const string TerminTyp = "Termin";
    private const string SpielauftragTyp = "Spielauftrag";

    /// <summary>
    /// Ermittelt, ob der Termin gelöscht werden darf und was dabei mitgelöscht würde.
    /// </summary>
    /// <param name="terminId">Die Id des Termins.</param>
    /// <returns>Eine Task, deren Ergebnis die Vorschau enthält.</returns>
    /// <exception cref="HttpFehler">Der Termin existiert nicht (404).</exception>
    public async Task<TerminLoeschVorschauDto> Vorschau(int terminId)
    {
        var umfang = await LadeUmfang(terminId);
        return new TerminLoeschVorschauDto(
            umfang.Sperrgrund is null,
            umfang.Sperrgrund,
            umfang.Zusagen,
            umfang.Anwesenheiten,
            umfang.SpielauftragId is not null,
            umfang.DateiIds.Count);
    }

    /// <summary>Returns the files that deleting this appointment would delete.</summary>
    /// <param name="terminId">The appointment.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the attachment ids.</returns>
    public async Task<List<int>> DateiIds(int terminId) => (await LadeUmfang(terminId)).DateiIds;

    /// <summary>
    /// Löscht den Termin samt abhängigen Daten.
    /// </summary>
    /// <param name="terminId">Die Id des Termins.</param>
    /// <param name="benutzer">Die E-Mail-Adresse der angemeldeten Person, für das Ereignisprotokoll.</param>
    /// <returns>Eine Task, die den asynchronen Vorgang darstellt.</returns>
    /// <exception cref="HttpFehler">Der Termin existiert nicht (404) oder darf nicht gelöscht werden (409).</exception>
    public async Task Loesche(int terminId, string? benutzer)
    {
        var umfang = await LadeUmfang(terminId);
        if (umfang.Sperrgrund is { } grund) throw HttpFehler.Konflikt(grund);

        var speicherschluessel = await db.Dateianhaenge.AsNoTracking()
            .Where(d => umfang.DateiIds.Contains(d.Id))
            .Select(d => d.StorageKey)
            .ToListAsync();

        await using var tx = await db.Database.BeginTransactionAsync();

        await db.TerminZusagen.Where(z => z.TerminId == terminId).ExecuteDeleteAsync();
        await db.TerminAnwesenheiten.Where(a => a.TerminId == terminId).ExecuteDeleteAsync();
        await db.TerminMindestbesetzungen.Where(m => m.TerminId == terminId).ExecuteDeleteAsync();
        await db.Spielauftraege.Where(a => a.TerminId == terminId).ExecuteDeleteAsync();

        var spielauftragId = umfang.SpielauftragId;
        await db.DateianhangVerknuepfungen
            .Where(v => (v.EntityType == TerminTyp && v.EntityId == terminId)
                     || (v.EntityType == SpielauftragTyp && v.EntityId == spielauftragId))
            .ExecuteDeleteAsync();
        await db.Dateianhaenge.Where(d => umfang.DateiIds.Contains(d.Id)).ExecuteDeleteAsync();

        await db.Termine.Where(t => t.Id == terminId).ExecuteDeleteAsync();
        await tx.CommitAsync();

        await protokoll.Info(ProtokollBereich.SYSTEM,
            $"Termin gelöscht: {umfang.Bezeichnung} am {Datumsformat.Tagesdatum(umfang.Datum)}",
            $"Termin-Id {terminId}; {umfang.Zusagen} Zusagen, {umfang.Anwesenheiten} Anwesenheiten, {umfang.DateiIds.Count} Dateien",
            benutzer);

        await LoescheAusAblage(speicherschluessel, terminId, benutzer);
    }

    /// <summary>
    /// Löscht die Objekte aus der Ablage; ein Fehler dort bricht nichts ab, sondern wird protokolliert.
    /// </summary>
    /// <param name="speicherschluessel">Die Schlüssel der zu löschenden Objekte.</param>
    /// <param name="terminId">Die Id des gelöschten Termins, für die Meldung.</param>
    /// <param name="benutzer">Die angemeldete Person, für das Protokoll.</param>
    /// <returns>Eine Task, die den asynchronen Vorgang darstellt.</returns>
    private async Task LoescheAusAblage(List<string> speicherschluessel, int terminId, string? benutzer)
    {
        foreach (var schluessel in speicherschluessel)
        {
            try
            {
                await storage.Loesche(schluessel);
            }
            catch (Exception ex)
            {
                await protokoll.Warnung(ProtokollBereich.SYSTEM,
                    $"Datei zu gelöschtem Termin {terminId} blieb in der Ablage zurück",
                    $"{schluessel}: {ex.Message}", benutzer);
            }
        }
    }

    /// <summary>
    /// Liest aus der Datenbank, was am Termin hängt.
    /// </summary>
    /// <param name="terminId">Die Id des Termins.</param>
    /// <returns>Eine Task, deren Ergebnis den Umfang des Löschens enthält.</returns>
    /// <exception cref="HttpFehler">Der Termin existiert nicht (404).</exception>
    private async Task<Loeschumfang> LadeUmfang(int terminId)
    {
        var termin = await db.Termine.AsNoTracking()
            .Where(t => t.Id == terminId)
            .Select(t => new
            {
                t.Bezeichnung,
                t.Datum,
                t.Status,
                RechnungVorhanden = t.Rechnung != null,
                Rechnungsnummer = t.Rechnung == null ? null : t.Rechnung.Rechnungsnummer,
                SpielauftragId = t.Spielauftrag == null ? (int?)null : t.Spielauftrag.Id,
                SpielauftragDateiId = t.Spielauftrag == null ? null : t.Spielauftrag.DateianhangId,
            })
            .SingleOrDefaultAsync() ?? throw HttpFehler.NichtGefunden($"Termin {terminId} existiert nicht");

        var zusagen = await db.TerminZusagen.CountAsync(z => z.TerminId == terminId);
        var anwesenheiten = await db.TerminAnwesenheiten.CountAsync(a => a.TerminId == terminId);

        // Nur-an-diesem-Termin: Eine Datei gilt als "nur hier", wenn sie keine Verknüpfung zu einem
        // anderen Datensatz hat. Die Verknüpfung zum eigenen Spielauftrag zählt nicht als anderer.
        var spielauftragId = termin.SpielauftragId;
        var dateiIds = await db.DateianhangVerknuepfungen.AsNoTracking()
            .Where(v => v.EntityType == TerminTyp && v.EntityId == terminId)
            .Select(v => v.DateianhangId)
            .Where(dateiId => !db.DateianhangVerknuepfungen.Any(w => w.DateianhangId == dateiId
                && !(w.EntityType == TerminTyp && w.EntityId == terminId)
                && !(w.EntityType == SpielauftragTyp && w.EntityId == spielauftragId)))
            .ToListAsync();

        var alleDateiIds = new HashSet<int>(dateiIds);
        if (termin.SpielauftragDateiId is { } spielauftragDatei) alleDateiIds.Add(spielauftragDatei);

        return new Loeschumfang(
            termin.Bezeichnung, termin.Datum, spielauftragId, [.. alleDateiIds], zusagen, anwesenheiten,
            TerminPruefregeln.LoeschSperrgrund(termin.Status, termin.RechnungVorhanden, termin.Rechnungsnummer));
    }

    /// <summary>
    /// Fasst zusammen, was beim Löschen eines Termins betroffen ist.
    /// </summary>
    /// <param name="Bezeichnung">Die Bezeichnung des Termins.</param>
    /// <param name="Datum">Das Datum des Termins.</param>
    /// <param name="SpielauftragId">Die Id des Spielauftrags, oder <see langword="null"/>.</param>
    /// <param name="DateiIds">Die Ids der Dateien, die mit dem Termin gelöscht werden.</param>
    /// <param name="Zusagen">Die Zahl der Zusagen.</param>
    /// <param name="Anwesenheiten">Die Zahl der Anwesenheiten.</param>
    /// <param name="Sperrgrund">Der Grund, der das Löschen verbietet, oder <see langword="null"/>.</param>
    private sealed record Loeschumfang(
        string Bezeichnung,
        DateTime Datum,
        int? SpielauftragId,
        List<int> DateiIds,
        int Zusagen,
        int Anwesenheiten,
        string? Sperrgrund);
}
