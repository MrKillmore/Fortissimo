using Fortissimo.Api.Common;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared.Mitglieder;

namespace Fortissimo.Api.Mitglieder;

public sealed class MitgliederService(MitgliederRepository repository)
{
    public async Task<List<MitgliedDto>> FindAll() => (await repository.FindAll()).Select(Zu).ToList();

    public async Task<MitgliedDto> FindById(int id) =>
        Zu(await repository.FindById(id) ?? throw HttpFehler.NichtGefunden($"Mitglied {id} existiert nicht"));

    public async Task<MitgliedDto> Create(CreateMitgliedDto dto)
    {
        await PruefeZuordnungen(dto.AmtIds, dto.ProbenreihenIds);
        return Zu(await repository.Create(dto));
    }

    public async Task<MitgliedDto> Update(int id, UpdateMitgliedDto dto)
    {
        // Diese Vorabpruefung sieht aus wie die fuenf, die Befund B4 entfernt hat - sie ist
        // aber keine: Sie legt die REIHENFOLGE der Fehlermeldungen fest. Wer ein unbekanntes
        // Mitglied mit einer erfundenen Amt-Id aktualisiert, bekommt "Mitglied 9999 existiert
        // nicht" (404) und nicht "Amt 5 existiert nicht" (400) - die erste Meldung ist die
        // nuetzlichere. Ohne sie liefe `PruefeZuordnungen` zuerst.
        _ = await repository.FindById(id) ?? throw HttpFehler.NichtGefunden($"Mitglied {id} existiert nicht");
        await PruefeZuordnungen(
            dto.AmtIds is { Gesetzt: true } ? dto.AmtIds.Wert : null,
            dto.ProbenreihenIds is { Gesetzt: true } ? dto.ProbenreihenIds.Wert : null);
        return Zu(await repository.Update(id, dto));
    }

    /// Vorabpruefung statt Fremdschluessel-Verletzung: Eine erfundene Id ergibt eine
    /// verstaendliche 400 mit Namen des Feldes, keine 500. Bei den Aemtern faengt sie
    /// zusaetzlich den Fall ab, dass die Id zwar ein Stammdatenwert ist, aber aus einer
    /// anderen Kategorie stammt - fremdschluesseltechnisch waere das in Ordnung, fachlich
    /// waere ein Register als Amt Unsinn.
    private async Task PruefeZuordnungen(List<int>? amtIds, List<int>? probenreihenIds)
    {
        if (amtIds is not null)
        {
            var fehlend = await repository.FehlendeAemter(amtIds);
            if (fehlend.Count > 0) throw HttpFehler.Ungueltig($"Amt {fehlend[0]} existiert nicht");
        }

        if (probenreihenIds is null) return;
        var fehlendeReihen = await repository.FehlendeProbenreihen(probenreihenIds);
        if (fehlendeReihen.Count > 0) throw HttpFehler.Ungueltig($"Probenreihe {fehlendeReihen[0]} existiert nicht");
    }

    private static MitgliedDto Zu(Mitglied m) => new(
        m.Id, m.Mitgliedsnummer, m.AnredeId, m.Vorname, m.Nachname, m.GeschlechtId, m.Geburtsdatum, m.Strasse,
        m.Plz, m.Ort, m.Telefon, m.Email, m.MitgliedsstatusId, m.Eintrittsdatum, m.Austrittsdatum, m.RegisterId,
        m.UserId, m.CreatedAt, m.NimmtAnSpielterminenTeil, m.BenachrichtigungPerEmail,
        m.AltId, m.JackengroesseId, m.HosengroesseId, BerechneMinderjaehrig(m.Geburtsdatum),
        [.. m.MitgliedAmt.Select(z => new AmtZeileDto(m.Id, z.AmtId))],
        [.. m.MitgliedProbenreihe.Select(z => new ProbenreiheZeileDto(m.Id, z.ProbenreiheId))]);

    /// Alter zum heutigen Tag; ein im laufenden Jahr noch nicht gehabter Geburtstag zieht
    /// ein Jahr ab. Geburtsdatum ist ein reines Datum (Mitternacht, siehe
    /// ZeitstempelKonvention), deshalb der Vergleich gegen UTC-"heute" statt gegen die
    /// Prozess-Zeitzone.
    private static bool BerechneMinderjaehrig(DateTime? geburtsdatum)
    {
        if (geburtsdatum is null) return false;
        var heute = DateTime.UtcNow;
        var g = geburtsdatum.Value;
        var alter = heute.Year - g.Year;
        var nochNichtGehabt = heute.Month < g.Month || (heute.Month == g.Month && heute.Day < g.Day);
        if (nochNichtGehabt) alter--;
        return alter < 18;
    }
}
