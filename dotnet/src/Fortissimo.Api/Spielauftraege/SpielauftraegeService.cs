using Fortissimo.Api.Common;
using Fortissimo.Api.Dateianhaenge;
using Fortissimo.Api.Kunden;
using Fortissimo.Api.Pdf;
using Fortissimo.Api.Termine;
using Fortissimo.Api.Vereinsdaten;
using Fortissimo.Data;
using Fortissimo.Shared;
using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Spielauftraege;
using Fortissimo.Shared.Termine;

namespace Fortissimo.Api.Spielauftraege;

/// <summary>
/// Spielauftraege (Vertraege) zu Terminen - erzeugt beim Anlegen sofort das PDF und legt
/// es in der Kundenakte ab.
/// </summary>
public sealed class SpielauftraegeService(
    SpielauftraegeRepository repository,
    TermineRepository termineRepository,
    KundenRepository kundenRepository,
    PdfService pdf,
    VereinsdatenService vereinsdaten,
    DateianhaengeService dateianhaenge,
    FortissimoDbContext db)
{
    private const string DokumentKategorieWert = Dateikategorien.Dokument;

    public async Task<List<SpielauftragMitTerminDto>> FindAll() =>
        (await repository.FindAll()).Select(ZuMitTermin).ToList();

    public async Task<SpielauftragDto> Create(int terminId, int hochgeladenVonUserId)
    {
        var termin = await termineRepository.FindById(terminId) ?? throw HttpFehler.NichtGefunden($"Termin {terminId} existiert nicht");
        // Anders als bei der Rechnung explizit auf null geprueft, nicht falsy: ein
        // kostenloser Auftritt (PreisCent 0) bekommt trotzdem einen Vertrag - er braucht
        // nur keine Rechnung (siehe RechnungenService.Create).
        if (termin.PreisCent is null) throw HttpFehler.Ungueltig("Termin hat keinen Preis - kein Spielauftrag nötig");
        if (termin.KundeId is null) throw HttpFehler.Ungueltig("Termin hat keinen Kunden zugeordnet");

        if (await repository.FindByTerminId(terminId) is not null)
            throw HttpFehler.Konflikt("Für diesen Termin existiert bereits ein Spielauftrag");

        var kunde = await kundenRepository.FindById(termin.KundeId.Value) ?? throw HttpFehler.NichtGefunden($"Kunde {termin.KundeId} existiert nicht");

        var spielauftrag = await repository.Create(terminId);

        var pdfBytes = pdf.RenderSpielauftrag(new SpielauftragPdfData(
            await vereinsdaten.FuerDruck(),
            await vereinsdaten.TexteFuer(Dokumentart.SPIELAUFTRAG),
            new SpielauftragTerminDaten(
                termin.Bezeichnung, termin.Datum, termin.Auftrittsort, termin.AuftrittsortUhrzeit,
                termin.Treffpunkt, termin.TreffpunktUhrzeit, termin.DauerGesamtMinuten, termin.DauerAuftrittMinuten, termin.PreisCent),
            new AnschriftFuerDruck(kunde.Name, kunde.Ansprechpartner, kunde.Strasse, kunde.Plz, kunde.Ort)));

        var kategorieId = await KategorieId();

        // Wie bei der Rechnung: ab in die Kundenakte, siehe RechnungenService.Create.
        var anhang = await dateianhaenge.UploadBytes(
            Dokumentname.DokumentDateiname("Spielauftrag", spielauftrag.Id, termin.Bezeichnung, termin.Datum),
            "application/pdf",
            pdfBytes,
            new CreateDateianhangDto { KategorieId = kategorieId, EntityType = "Kunde", EntityId = kunde.Id },
            hochgeladenVonUserId);

        // Seit v3.1.0 haengt das PDF an BEIDEN: in der Kundenakte, wo alle Unterlagen
        // desselben Kunden stehen, UND am Vorgang selbst. Vorher war das ein
        // Entweder-oder - eine Datei kannte genau einen Bezug -, und die Wahl fiel auf den
        // Kunden, weil das PDF dort gebraucht wird.
        await dateianhaenge.Verknuepfe(anhang.Id, new CreateVerknuepfungDto
        {
            EntityType = "Spielauftrag",
            EntityId = spielauftrag.Id,
        });

        return Zu(await repository.SetzeDateianhang(spielauftrag.Id, anhang.Id));
    }

    /// Loescht den Spielauftrag - und mit ihm das erzeugte PDF.
    ///
    /// Ausdruecklich beides: Der Nutzer hat am 2026-09-17 entschieden, dass ein Loeschen
    /// ueber den Termin auch die Datei mitnimmt ("wenn die ueber den Termin geloescht wird,
    /// muss auch die Datei weg"). Umgekehrt gilt dasselbe - wer die Datei im Dateibrowser
    /// loescht, loescht den Spielauftrag mit. Eine Regel in beide Richtungen statt zweier
    /// Sonderfaelle.
    ///
    /// Reihenfolge: erst der Datensatz, dann die Datei. Der Aufruf von
    /// `DateianhaengeService.Delete` raeumt danach nichts mehr nach - der Spielauftrag ist weg -
    /// und es entsteht keine Rueckkopplung zwischen den beiden Diensten.
    /// <summary>Returns the files that deleting this performance contract would delete.</summary>
    /// <param name="id">The performance contract.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the attachment ids.</returns>
    public async Task<List<int>> DateiIds(int id) =>
        (await repository.FindById(id))?.DateianhangId is { } datei ? [datei] : [];

    public async Task Delete(int id)
    {
        var eintrag = await repository.FindById(id)
            ?? throw HttpFehler.NichtGefunden($"Spielauftrag {id} existiert nicht");
        var dateianhangId = eintrag.DateianhangId;

        await repository.Delete(eintrag);

        if (dateianhangId is { } anhangId) await dateianhaenge.Delete(anhangId);
    }

    public async Task<SpielauftragDto> UpdateStatus(int id, SpielauftragStatus status)
    {
        var existing = await repository.FindById(id) ?? throw HttpFehler.NichtGefunden($"Spielauftrag {id} existiert nicht");

        var updated = await repository.UpdateStatus(id, status);

        if (status == SpielauftragStatus.UNTERSCHRIEBEN)
        {
            var termin = await termineRepository.FindById(existing.TerminId);
            if (termin is { Status: TerminStatus.ANGEFRAGT or TerminStatus.VERFUEGBARKEIT_WIRD_GEKLAERT })
                await termineRepository.Update(existing.TerminId, new UpdateTerminDto { Status = Feld<TerminStatus?>.Mit(TerminStatus.BESTAETIGT) });
        }

        return Zu(updated);
    }

    private Task<int> KategorieId() => Dateikategorie.Id(db, DokumentKategorieWert);

    private static SpielauftragDto Zu(Fortissimo.Data.Entitaeten.Spielauftrag s) => new(
        s.Id, s.TerminId, s.Status, s.CreatedAt, s.VersendetAm, s.VersendetAn, s.DateianhangId);

    private static SpielauftragMitTerminDto ZuMitTermin(Fortissimo.Data.Entitaeten.Spielauftrag s) => new(
        s.Id, s.TerminId, s.Status, s.CreatedAt, s.VersendetAm, s.VersendetAn, s.DateianhangId,
        new SpielauftragTerminInfoDto(s.Termin.Id, s.Termin.Bezeichnung));
}
