using Fortissimo.Api.Common;
using Fortissimo.Api.Dateianhaenge;
using Fortissimo.Api.Kunden;
using Fortissimo.Api.Pdf;
using Fortissimo.Api.Termine;
using Fortissimo.Api.Vereinsdaten;
using Fortissimo.Data;
using Fortissimo.Shared;
using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Shared.Rechnungen;

namespace Fortissimo.Api.Rechnungen;

/// <summary>
/// Rechnungen zu Terminen - erzeugt beim Anlegen sofort das PDF und legt es in der
/// Kundenakte ab.
/// </summary>
public sealed class RechnungenService(
    RechnungenRepository repository,
    TermineRepository termineRepository,
    KundenRepository kundenRepository,
    PdfService pdf,
    VereinsdatenService vereinsdaten,
    DateianhaengeService dateianhaenge,
    TerminAbschlussService abschluss,
    FortissimoDbContext db)
{
    private const string RechnungKategorieWert = Dateikategorien.Rechnung;

    public async Task<List<RechnungMitTerminDto>> FindAll() =>
        (await repository.FindAll()).Select(ZuMitTermin).ToList();

    public async Task<RechnungDto> Create(int terminId, int hochgeladenVonUserId)
    {
        var termin = await termineRepository.FindById(terminId) ?? throw HttpFehler.NichtGefunden($"Termin {terminId} existiert nicht");
        // Ein Termin mit PreisCent 0 braucht ebenso wenig eine Rechnung wie einer ohne
        // Preis - anders als beim Spielauftrag, wo ein kostenloser Auftritt trotzdem einen
        // Vertrag bekommt (SpielauftraegeService.Create).
        if (termin.PreisCent is null or 0) throw HttpFehler.Ungueltig("Termin hat keinen Preis - keine Rechnung nötig");
        if (termin.KundeId is null) throw HttpFehler.Ungueltig("Termin hat keinen Kunden zugeordnet");

        if (await repository.FindByTerminId(terminId) is not null)
            throw HttpFehler.Konflikt("Für diesen Termin existiert bereits eine Rechnung");

        var kunde = await kundenRepository.FindById(termin.KundeId.Value) ?? throw HttpFehler.NichtGefunden($"Kunde {termin.KundeId} existiert nicht");

        // Der Satz kommt aus den Vereinsdaten und wird an der Rechnung festgeschrieben:
        // aendert der Verein ihn spaeter, darf sich diese Rechnung nicht mitverschieben.
        var verein = await vereinsdaten.Lade();
        var steuersatzProzent = verein.Kleinunternehmer ? 0 : verein.UmsatzsteuerProzent;
        var steuerbetragCent = Steuer.AusBrutto(termin.PreisCent.Value, steuersatzProzent);
        var rechnung = await repository.Create(terminId, termin.PreisCent.Value, steuersatzProzent, steuerbetragCent);

        var pdfBytes = pdf.RenderRechnung(new RechnungPdfData(
            await vereinsdaten.FuerDruck(),
            await vereinsdaten.TexteFuer(Dokumentart.RECHNUNG),
            // Bis v3.1.14 stand hier `rechnung.Id`, also der laufende Datenbankschlüssel
            // über ALLE Rechnungen hinweg - er sagte nichts über den Termin aus, zu dem
            // die Rechnung gehört.
            rechnung.Rechnungsnummer ?? rechnung.Id.ToString(),
            rechnung.CreatedAt,
            new RechnungTerminDaten(termin.Bezeichnung, termin.Datum),
            new AnschriftFuerDruck(kunde.Name, kunde.Ansprechpartner, kunde.Strasse, kunde.Plz, kunde.Ort),
            rechnung.BruttoCent,
            rechnung.SteuersatzProzent,
            rechnung.SteuerbetragCent));

        var kategorieId = await KategorieId();

        // Wie beim Spielauftrag: ab in die Kundenakte, nicht in eine Ablage daneben - dort
        // steht das PDF neben allen anderen Unterlagen des Kunden.
        var anhang = await dateianhaenge.UploadBytes(
            Dokumentname.DokumentDateiname("Rechnung", rechnung.Id, termin.Bezeichnung, termin.Datum),
            "application/pdf",
            pdfBytes,
            new CreateDateianhangDto { KategorieId = kategorieId, EntityType = "Kunde", EntityId = kunde.Id },
            hochgeladenVonUserId);

        // Seit v3.1.0 haengt das PDF an BEIDEN: in der Kundenakte, wo alle Unterlagen
        // desselben Kunden stehen, UND am Vorgang selbst. Vorher war das ein
        // Entweder-oder - eine Datei kannte genau einen Bezug -, und die Wahl fiel auf den
        // Kunden, weil das PDF dort gebraucht wird. Der Vorgang merkt sich seine Datei
        // weiterhin zusaetzlich ueber `dateianhangId`; das ist der direkte Weg, die
        // Verknuepfung der sichtbare.
        await dateianhaenge.Verknuepfe(anhang.Id, new CreateVerknuepfungDto
        {
            EntityType = "Rechnung",
            EntityId = rechnung.Id,
        });

        return Zu(await repository.SetzeDateianhang(rechnung.Id, anhang.Id));
    }

    /// Loescht die Rechnung - und mit ihm das erzeugte PDF.
    ///
    /// Ausdruecklich beides: Der Nutzer hat am 2026-09-17 entschieden, dass ein Loeschen
    /// ueber den Termin auch die Datei mitnimmt ("wenn die ueber den Termin geloescht wird,
    /// muss auch die Datei weg"). Umgekehrt gilt dasselbe - wer die Datei im Dateibrowser
    /// loescht, loescht die Rechnung mit. Eine Regel in beide Richtungen statt zweier
    /// Sonderfaelle.
    ///
    /// Reihenfolge: erst der Datensatz, dann die Datei. Der Aufruf von
    /// `DateianhaengeService.Delete` raeumt danach nichts mehr nach - die Rechnung ist weg -
    /// und es entsteht keine Rueckkopplung zwischen den beiden Diensten.
    /// <summary>Returns the files that deleting this invoice would delete.</summary>
    /// <param name="id">The invoice.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the attachment ids.</returns>
    public async Task<List<int>> DateiIds(int id) =>
        (await repository.FindById(id))?.DateianhangId is { } datei ? [datei] : [];

    public async Task Delete(int id)
    {
        var eintrag = await repository.FindById(id)
            ?? throw HttpFehler.NichtGefunden($"Rechnung {id} existiert nicht");
        var dateianhangId = eintrag.DateianhangId;

        await repository.Delete(eintrag);

        if (dateianhangId is { } anhangId) await dateianhaenge.Delete(anhangId);
    }

    public async Task<RechnungDto> Update(int id, UpdateRechnungDto dto)
    {
        var r = await repository.Aktualisiere(id, dto) ?? throw HttpFehler.NichtGefunden($"Rechnung {id} existiert nicht");
        // Bezahlt oder storniert kann den Termin abschliessen - auch bei einer Vorauszahlung, sobald er durchgefuehrt ist.
        await abschluss.PruefeUndSchliesse(r.TerminId);
        return Zu(r);
    }

    private Task<int> KategorieId() => Dateikategorie.Id(db, RechnungKategorieWert);

    private static RechnungDto Zu(Fortissimo.Data.Entitaeten.Rechnung r) => new(
        r.Id, r.TerminId, r.Rechnungsnummer, r.BruttoCent, r.SteuersatzProzent, r.SteuerbetragCent, r.Zahlungsart, r.Status,
        r.CreatedAt, r.VersendetAm, r.VersendetAn, r.DateianhangId);

    private static RechnungMitTerminDto ZuMitTermin(Fortissimo.Data.Entitaeten.Rechnung r) => new(
        r.Id, r.TerminId, r.Rechnungsnummer, r.BruttoCent, r.SteuersatzProzent, r.SteuerbetragCent, r.Zahlungsart, r.Status,
        r.CreatedAt, r.VersendetAm, r.VersendetAn, r.DateianhangId, new RechnungTerminInfoDto(r.Termin.Id, r.Termin.Bezeichnung));
}
