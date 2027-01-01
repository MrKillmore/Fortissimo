using Fortissimo.Api.Common;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared.Kunden;

namespace Fortissimo.Api.Kunden;

public sealed class KundenService(KundenRepository repository)
    : BaseService<Kunde, KundeDto, CreateKundeDto, UpdateKundeDto, int>(repository)
{
    protected override string Bezeichnung => "Kunde";

    protected override KundeDto Zu(Kunde k) => new(
        k.Id, k.AltId, k.Name, k.Status, k.Ansprechpartner, k.Strasse, k.Plz, k.Ort, k.Telefon, k.Email,
        k.StandardAuftrittsort, k.StandardAuftrittsortUhrzeit, k.StandardTreffpunkt, k.StandardTreffpunktUhrzeit,
        k.StandardAblaufplan, k.StandardDauerGesamtMinuten, k.StandardDauerAuftrittMinuten, k.CreatedAt);

    /// `Status` wird beim Anlegen nicht gesetzt - die Spalte hat einen Datenbank-Vorgabewert
    /// (ERSTANFRAGE), und `CreateKundeDto` kennt das Feld gar nicht.
    protected override Kunde Auf(CreateKundeDto dto) => new()
    {
        Name = dto.Name, Ansprechpartner = dto.Ansprechpartner, Strasse = dto.Strasse, Plz = dto.Plz, Ort = dto.Ort,
        Telefon = dto.Telefon, Email = dto.Email, StandardAuftrittsort = dto.StandardAuftrittsort,
        StandardAuftrittsortUhrzeit = dto.StandardAuftrittsortUhrzeit, StandardTreffpunkt = dto.StandardTreffpunkt,
        StandardTreffpunktUhrzeit = dto.StandardTreffpunktUhrzeit, StandardAblaufplan = dto.StandardAblaufplan,
        StandardDauerGesamtMinuten = dto.StandardDauerGesamtMinuten,
        StandardDauerAuftrittMinuten = dto.StandardDauerAuftrittMinuten,
    };

    /// Name (Pflichttext) und Status (Enum) lassen sich nicht auf null setzen; alle uebrigen
    /// Felder sind echte Nullable-Spalten und werden auch bei explizitem null uebernommen,
    /// also geloescht, statt stillschweigend uebergangen zu werden.
    protected override Task Uebernehmen(Kunde k, UpdateKundeDto dto)
    {
        if (dto.Name.Gesetzt) k.Name = dto.Name.Wert!;
        if (dto.Status.Gesetzt) k.Status = dto.Status.Wert!.Value;
        if (dto.Ansprechpartner.Gesetzt) k.Ansprechpartner = dto.Ansprechpartner.Wert;
        if (dto.Strasse.Gesetzt) k.Strasse = dto.Strasse.Wert;
        if (dto.Plz.Gesetzt) k.Plz = dto.Plz.Wert;
        if (dto.Ort.Gesetzt) k.Ort = dto.Ort.Wert;
        if (dto.Telefon.Gesetzt) k.Telefon = dto.Telefon.Wert;
        if (dto.Email.Gesetzt) k.Email = dto.Email.Wert;
        if (dto.StandardAuftrittsort.Gesetzt) k.StandardAuftrittsort = dto.StandardAuftrittsort.Wert;
        if (dto.StandardAuftrittsortUhrzeit.Gesetzt) k.StandardAuftrittsortUhrzeit = dto.StandardAuftrittsortUhrzeit.Wert;
        if (dto.StandardTreffpunkt.Gesetzt) k.StandardTreffpunkt = dto.StandardTreffpunkt.Wert;
        if (dto.StandardTreffpunktUhrzeit.Gesetzt) k.StandardTreffpunktUhrzeit = dto.StandardTreffpunktUhrzeit.Wert;
        if (dto.StandardAblaufplan.Gesetzt) k.StandardAblaufplan = dto.StandardAblaufplan.Wert;
        if (dto.StandardDauerGesamtMinuten.Gesetzt) k.StandardDauerGesamtMinuten = dto.StandardDauerGesamtMinuten.Wert;
        if (dto.StandardDauerAuftrittMinuten.Gesetzt) k.StandardDauerAuftrittMinuten = dto.StandardDauerAuftrittMinuten.Wert;
        return Task.CompletedTask;
    }
}
