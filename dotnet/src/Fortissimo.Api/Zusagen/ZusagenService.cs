using Fortissimo.Api.Common;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared.Zusagen;

namespace Fortissimo.Api.Zusagen;

public sealed class ZusagenService(ZusagenRepository repository)
{
    public async Task<List<ZusageDto>> FindAllForTermin(int terminId) =>
        (await repository.FindAllForTermin(terminId)).Select(Zu).ToList();

    /// Alle Zusagen eines Mitglieds mit den Eckdaten des Termins und der Anwesenheit -
    /// fuer den Zusagen-Reiter auf der Mitgliedseite.
    public async Task<List<ZusageMitTerminDto>> FindAllForMitglied(int mitgliedId)
    {
        _ = await repository.FindMitgliedById(mitgliedId) ?? throw HttpFehler.NichtGefunden($"Mitglied {mitgliedId} existiert nicht");

        var zusagen = await repository.FindAllForMitglied(mitgliedId);
        var anwesenheiten = await repository.FindAnwesenheitTerminIds(mitgliedId);
        var anwesendSet = anwesenheiten.ToHashSet();

        return zusagen.Select(z => new ZusageMitTerminDto(
            z.Id, z.TerminId, z.Status, anwesendSet.Contains(z.TerminId),
            new ZusageTerminInfoDto(z.Termin.Id, z.Termin.Bezeichnung, z.Termin.Datum, z.Termin.Status, z.Termin.Terminart.Wert))).ToList();
    }

    public async Task<ZusageDto> Create(int terminId, CreateZusageDto dto)
    {
        _ = await repository.FindTerminById(terminId) ?? throw HttpFehler.NichtGefunden($"Termin {terminId} existiert nicht");
        return Zu(await repository.Create(terminId, dto.MitgliedId!.Value));
    }

    /// Erzeugt die fehlenden Zusagesaetze eines Termins. Bereits gegebene Antworten
    /// bleiben unangetastet - der Knopf ist damit nach einem Neuzugang gefahrlos ein
    /// zweites Mal drueckbar.
    // jetztUtc ist optional und existiert nur fuer Tests der Europe/Berlin-Umrechnung in
    // FindKandidatenIds (siehe dort) - der Controller ruft ohne Angabe auf, dann gilt die
    // tatsaechliche aktuelle Zeit.
    public async Task<GeneriereErgebnisDto> Generiere(int terminId, bool nurSpielterminteilnehmer, DateTime? jetztUtc = null)
    {
        _ = await repository.FindTerminById(terminId) ?? throw HttpFehler.NichtGefunden($"Termin {terminId} existiert nicht");

        var kandidaten = await repository.FindKandidatenIds(nurSpielterminteilnehmer, jetztUtc);
        var angelegt = await repository.CreateManyZusagen(terminId, kandidaten);

        // Ohne diese Zahlen saehen "nichts passiert" und "alle waren schon da" gleich aus.
        return new GeneriereErgebnisDto(angelegt, kandidaten.Count - angelegt);
    }

    public async Task<ZusageDto> Update(int id, UpdateZusageDto dto)
    {
        var z = await repository.Update(id, dto.Status!.Value) ?? throw HttpFehler.NichtGefunden($"Zusage {id} existiert nicht");
        return Zu(z);
    }

    public async Task Delete(int id)
    {
        _ = await repository.FindById(id) ?? throw HttpFehler.NichtGefunden($"Zusage {id} existiert nicht");
        await repository.Delete(id);
    }

    public async Task<int> DeleteAllForTermin(int terminId)
    {
        _ = await repository.FindTerminById(terminId) ?? throw HttpFehler.NichtGefunden($"Termin {terminId} existiert nicht");
        return await repository.DeleteAllForTermin(terminId);
    }

    private static ZusageDto Zu(TerminZusage z) => new(z.Id, z.TerminId, z.MitgliedId, z.Uuid, z.Status);
}
