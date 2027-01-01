using Fortissimo.Api.Common;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared.Ausruestungsgegenstaende;

namespace Fortissimo.Api.Ausruestungsgegenstaende;

public sealed class AusruestungsgegenstaendeService(AusruestungsgegenstaendeRepository repository)
    : BaseService<Ausruestungsgegenstand, AusruestungsgegenstandDto,
        CreateAusruestungsgegenstandDto, UpdateAusruestungsgegenstandDto, int>(repository)
{
    protected override string Bezeichnung => "Ausrüstungsgegenstand";

    protected override AusruestungsgegenstandDto Zu(Ausruestungsgegenstand a) => new(
        a.Id, a.AusruestungstypId, a.InstrumententypId, a.Auspraegung, a.Inventarnummer, a.Anschaffungsdatum,
        a.AnschaffungspreisCent, a.AusgegebenAnMitgliedId, a.Ausgabedatum, a.Ausgemustert, a.CreatedAt);

    protected override Ausruestungsgegenstand Auf(CreateAusruestungsgegenstandDto dto) => new()
    {
        AusruestungstypId = dto.AusruestungstypId!.Value,
        InstrumententypId = dto.InstrumententypId,
        Auspraegung = dto.Auspraegung,
        Inventarnummer = dto.Inventarnummer,
        Anschaffungsdatum = dto.Anschaffungsdatum,
        AnschaffungspreisCent = dto.AnschaffungspreisCent,
        AusgegebenAnMitgliedId = dto.AusgegebenAnMitgliedId,
        Ausgabedatum = dto.Ausgabedatum,
        Ausgemustert = dto.Ausgemustert ?? false,
    };

    /// AusruestungstypId ist ein Pflicht-Fremdschluessel und lehnt ein gesetztes null schon
    /// per `[FeldPflicht]` ab. Ausgemustert ist ebenfalls NOT NULL, aber ein reiner
    /// Umschalter - ein gesetztes null wird stillschweigend uebergangen, statt einen
    /// EF-Fehler beim Speichern zu riskieren. Alle uebrigen Felder bleiben loeschbar.
    protected override Task Uebernehmen(Ausruestungsgegenstand a, UpdateAusruestungsgegenstandDto dto)
    {
        if (dto.AusruestungstypId.Gesetzt) a.AusruestungstypId = dto.AusruestungstypId.Wert!.Value;
        if (dto.InstrumententypId.Gesetzt) a.InstrumententypId = dto.InstrumententypId.Wert;
        if (dto.Auspraegung.Gesetzt) a.Auspraegung = dto.Auspraegung.Wert;
        if (dto.Inventarnummer.Gesetzt) a.Inventarnummer = dto.Inventarnummer.Wert;
        if (dto.Anschaffungsdatum.Gesetzt) a.Anschaffungsdatum = dto.Anschaffungsdatum.Wert;
        if (dto.AnschaffungspreisCent.Gesetzt) a.AnschaffungspreisCent = dto.AnschaffungspreisCent.Wert;
        if (dto.AusgegebenAnMitgliedId.Gesetzt) a.AusgegebenAnMitgliedId = dto.AusgegebenAnMitgliedId.Wert;
        if (dto.Ausgabedatum.Gesetzt) a.Ausgabedatum = dto.Ausgabedatum.Wert;
        if (dto.Ausgemustert is { Gesetzt: true, Wert: not null }) a.Ausgemustert = dto.Ausgemustert.Wert.Value;
        return Task.CompletedTask;
    }
}
