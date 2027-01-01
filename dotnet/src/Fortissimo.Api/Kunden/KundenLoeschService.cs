using Fortissimo.Api.Common;
using Fortissimo.Api.Protokoll;
using Fortissimo.Api.Storage;
using Fortissimo.Data;
using Fortissimo.Shared;
using Fortissimo.Shared.Kunden;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Kunden;

/// <summary>
/// Provides deleting a customer while keeping the history of the club.
/// </summary>
/// <remarks>
/// <para>
/// Open appointments (requested, availability being checked or confirmed) block the deletion. All other appointments stay, keep the customer's
/// name as text and lose the link.
/// </para>
/// <para>
/// The documents of invoices and performance contracts are filed with the customer. They must survive, so they move
/// to their appointment. Files that hang on the customer alone are deleted; files with further links keep those.
/// </para>
/// <para>
/// All database steps run in one transaction. The object storage is touched afterwards: the worst case is an
/// invisible object, never a half deleted customer.
/// </para>
/// </remarks>
/// <param name="db">The database context.</param>
/// <param name="storage">The object storage.</param>
/// <param name="protokoll">The event log.</param>
public sealed class KundenLoeschService(FortissimoDbContext db, IStorage storage, IProtokoll protokoll)
{
    /// <summary>The entity type of file links to customers.</summary>
    private const string KundeTyp = "Kunde";

    /// <summary>The entity type of file links to appointments.</summary>
    private const string TerminTyp = "Termin";

    /// <summary>The entity type of file links to invoices.</summary>
    private const string RechnungTyp = "Rechnung";

    /// <summary>The entity type of file links to performance contracts.</summary>
    private const string SpielauftragTyp = "Spielauftrag";

    /// <summary>Returns what is attached to the customer.</summary>
    /// <param name="kundeId">The customer.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the preview.</returns>
    /// <exception cref="HttpFehler">The customer does not exist (404).</exception>
    public async Task<KundeLoeschVorschauDto> Vorschau(int kundeId)
    {
        var umfang = await LadeUmfang(kundeId);
        int Anzahl(TerminStatus status) => umfang.Termine.Count(t => t.Status == status);
        var offene = Offene(umfang);

        return new KundeLoeschVorschauDto(
            offene.Count == 0,
            offene,
            Anzahl(TerminStatus.DURCHGEFUEHRT),
            Anzahl(TerminStatus.ABGESCHLOSSEN),
            Anzahl(TerminStatus.STORNIERT),
            umfang.Termine.Count(t => t.HatRechnung),
            umfang.Termine.Count(t => t.HatSpielauftrag),
            umfang.DateiIds.Count,
            umfang.Termine.Count(t => t is { Status: TerminStatus.DURCHGEFUEHRT, PreisCent: > 0, HatRechnung: false }));
    }

    /// <summary>Returns the files that deleting this customer would delete.</summary>
    /// <param name="kundeId">The customer.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the attachment ids.</returns>
    /// <exception cref="HttpFehler">The customer does not exist (404).</exception>
    public async Task<List<int>> DateiIds(int kundeId) => (await LadeUmfang(kundeId)).DateiIds;

    /// <summary>Deletes the customer.</summary>
    /// <param name="kundeId">The customer.</param>
    /// <param name="benutzer">The e-mail address of the signed-in person, for the event log.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="HttpFehler">The customer does not exist (404) or still has open appointments (409).</exception>
    public async Task Loesche(int kundeId, string? benutzer)
    {
        var umfang = await LadeUmfang(kundeId);
        var offene = Offene(umfang);
        if (offene.Count > 0)
        {
            var namen = string.Join(", ", offene.Select(t => $"{t.Bezeichnung} am {Datumsformat.Tagesdatum(t.Datum)}"));
            throw HttpFehler.Konflikt($"Der Kunde hat noch offene Termine: {namen}");
        }

        var speicherschluessel = await db.Dateianhaenge.AsNoTracking()
            .Where(d => umfang.DateiIds.Contains(d.Id))
            .Select(d => d.StorageKey)
            .ToListAsync();

        await using var tx = await db.Database.BeginTransactionAsync();

        await VerschiebeDokumenteAnTermine(umfang.Dokumente);
        await db.DateianhangVerknuepfungen
            .Where(v => v.EntityType == KundeTyp && v.EntityId == kundeId)
            .ExecuteDeleteAsync();
        await db.Dateianhaenge.Where(d => umfang.DateiIds.Contains(d.Id)).ExecuteDeleteAsync();

        var name = umfang.Name;
        await db.Termine.Where(t => t.KundeId == kundeId).ExecuteUpdateAsync(s => s
            .SetProperty(t => t.KundeName, name)
            .SetProperty(t => t.KundeId, (int?)null));
        await db.Kunden.Where(k => k.Id == kundeId).ExecuteDeleteAsync();
        await tx.CommitAsync();

        await protokoll.Info(ProtokollBereich.SYSTEM,
            $"Kunde gelöscht: {name}",
            $"Kunden-Id {kundeId}; {umfang.Termine.Count} Termine behalten den Namen, {umfang.DateiIds.Count} Dateien gelöscht",
            benutzer);

        await LoescheAusAblage(speicherschluessel, kundeId, benutzer);
    }

    /// <summary>Returns the appointments that block the deletion, ordered by date.</summary>
    /// <param name="umfang">What is attached to the customer.</param>
    /// <returns>The appointments that are still open.</returns>
    private static List<KundeOffenerTerminDto> Offene(Loeschumfang umfang) =>
    [
        .. umfang.Termine
            .Where(t => t.Status is TerminStatus.ANGEFRAGT or TerminStatus.VERFUEGBARKEIT_WIRD_GEKLAERT or TerminStatus.BESTAETIGT)
            .OrderBy(t => t.Datum)
            .Select(t => new KundeOffenerTerminDto(t.Id, t.Bezeichnung, t.Datum, t.Status)),
    ];

    /// <summary>Links each document of an invoice or contract to its appointment.</summary>
    /// <param name="dokumente">The documents filed with the customer and their appointments.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private async Task VerschiebeDokumenteAnTermine(List<Dokument> dokumente)
    {
        var dateiIds = dokumente.Select(d => d.DateiId).ToList();
        var vorhanden = await db.DateianhangVerknuepfungen.AsNoTracking()
            .Where(v => v.EntityType == TerminTyp && dateiIds.Contains(v.DateianhangId))
            .Select(v => new Dokument(v.DateianhangId, v.EntityId))
            .ToListAsync();

        db.DateianhangVerknuepfungen.AddRange(dokumente.Except(vorhanden).Select(d =>
            new Data.Entitaeten.DateianhangVerknuepfung { DateianhangId = d.DateiId, EntityType = TerminTyp, EntityId = d.TerminId }));
        await db.SaveChangesAsync();
    }

    /// <summary>Deletes the objects from storage; a failure there is logged and aborts nothing.</summary>
    /// <param name="speicherschluessel">The keys of the objects.</param>
    /// <param name="kundeId">The deleted customer, for the message.</param>
    /// <param name="benutzer">The signed-in person, for the event log.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private async Task LoescheAusAblage(List<string> speicherschluessel, int kundeId, string? benutzer)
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
                    $"Datei zu gelöschtem Kunden {kundeId} blieb in der Ablage zurück",
                    $"{schluessel}: {ex.Message}", benutzer);
            }
        }
    }

    /// <summary>Reads what is attached to the customer.</summary>
    /// <param name="kundeId">The customer.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the scope.</returns>
    /// <exception cref="HttpFehler">The customer does not exist (404).</exception>
    private async Task<Loeschumfang> LadeUmfang(int kundeId)
    {
        var name = await db.Kunden.AsNoTracking().Where(k => k.Id == kundeId).Select(k => k.Name).SingleOrDefaultAsync()
            ?? throw HttpFehler.NichtGefunden($"Kunde {kundeId} existiert nicht");

        var termine = await db.Termine.AsNoTracking()
            .Where(t => t.KundeId == kundeId)
            .Select(t => new Kundentermin(
                t.Id, t.Bezeichnung, t.Datum, t.Status, t.PreisCent, t.Rechnung != null, t.Spielauftrag != null))
            .ToListAsync();

        var dateiIds = await db.DateianhangVerknuepfungen.AsNoTracking()
            .Where(v => v.EntityType == KundeTyp && v.EntityId == kundeId)
            .Select(v => v.DateianhangId)
            .ToListAsync();

        var dokumente = await Dokumente(dateiIds);
        var dokumentIds = dokumente.Select(d => d.DateiId).ToHashSet();
        var weitereLinks = await db.DateianhangVerknuepfungen.AsNoTracking()
            .Where(v => dateiIds.Contains(v.DateianhangId) && !(v.EntityType == KundeTyp && v.EntityId == kundeId))
            .Select(v => v.DateianhangId)
            .ToListAsync();

        return new Loeschumfang(name, termine, dokumente,
            [.. dateiIds.Where(id => !dokumentIds.Contains(id) && !weitereLinks.Contains(id))]);
    }

    /// <summary>
    /// Returns which of the files are documents of an invoice or contract, each with its appointment. A document is
    /// recognised by the reference of the record or by the file link to it.
    /// </summary>
    /// <param name="dateiIds">The files filed with the customer.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the documents.</returns>
    private async Task<List<Dokument>> Dokumente(List<int> dateiIds)
    {
        var rechnungen = from r in db.Rechnungen
                         from v in db.DateianhangVerknuepfungen
                         where dateiIds.Contains(v.DateianhangId)
                               && (r.DateianhangId == v.DateianhangId
                                   || (v.EntityType == RechnungTyp && v.EntityId == r.Id))
                         select new { v.DateianhangId, r.TerminId };
        var auftraege = from a in db.Spielauftraege
                        from v in db.DateianhangVerknuepfungen
                        where dateiIds.Contains(v.DateianhangId)
                              && (a.DateianhangId == v.DateianhangId
                                  || (v.EntityType == SpielauftragTyp && v.EntityId == a.Id))
                        select new { v.DateianhangId, a.TerminId };

        var treffer = (await rechnungen.AsNoTracking().ToListAsync()).Concat(await auftraege.AsNoTracking().ToListAsync());
        return [.. treffer.Select(t => new Dokument(t.DateianhangId, t.TerminId)).Distinct()];
    }

    /// <summary>Represents an appointment of the customer.</summary>
    /// <param name="Id">The appointment id.</param>
    /// <param name="Bezeichnung">The title.</param>
    /// <param name="Datum">The date.</param>
    /// <param name="Status">The status.</param>
    /// <param name="PreisCent">The price in cents, or <see langword="null"/>.</param>
    /// <param name="HatRechnung">A value indicating whether an invoice exists.</param>
    /// <param name="HatSpielauftrag">A value indicating whether a performance contract exists.</param>
    private sealed record Kundentermin(
        int Id, string Bezeichnung, DateTime Datum, TerminStatus Status, int? PreisCent,
        bool HatRechnung, bool HatSpielauftrag);

    /// <summary>Represents a document and the appointment it belongs to.</summary>
    /// <param name="DateiId">The attachment.</param>
    /// <param name="TerminId">The appointment.</param>
    private sealed record Dokument(int DateiId, int TerminId);

    /// <summary>Represents everything attached to a customer.</summary>
    /// <param name="Name">The name of the customer.</param>
    /// <param name="Termine">The appointments of the customer.</param>
    /// <param name="Dokumente">The documents of invoices and contracts filed with the customer.</param>
    /// <param name="DateiIds">The files that are deleted with the customer.</param>
    private sealed record Loeschumfang(
        string Name, List<Kundentermin> Termine, List<Dokument> Dokumente, List<int> DateiIds);
}
