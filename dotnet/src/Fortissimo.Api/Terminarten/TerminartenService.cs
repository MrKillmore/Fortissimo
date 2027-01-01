using Fortissimo.Api.Common;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared.Terminarten;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Terminarten;

public sealed class TerminartenService(TerminartenRepository repository, FortissimoDbContext db)
    : BaseService<Terminart, TerminartDto, CreateTerminartDto, UpdateTerminartDto, int>(repository)
{
    protected override string Bezeichnung => "Terminart";

    public override async Task<TerminartDto> Create(CreateTerminartDto dto)
    {
        await PruefeInstrumententypIds(dto.Mindestbesetzung.Select(z => z.InstrumententypId));
        await PruefeVortragsart(dto.VortragsartId);
        return await base.Create(dto);
    }

    public override async Task<TerminartDto> Update(int id, UpdateTerminartDto dto)
    {
        if (dto.Mindestbesetzung is { Gesetzt: true, Wert: not null })
            await PruefeInstrumententypIds(dto.Mindestbesetzung.Wert.Select(z => z.InstrumententypId));
        if (dto.VortragsartId.Gesetzt) await PruefeVortragsart(dto.VortragsartId.Wert);
        return await base.Update(id, dto);
    }

    /// Vorabpruefung, damit eine erfundene Instrumententyp-Id eine 400-Meldung ergibt
    /// statt einer Fremdschluessel-Verletzung als 500.
    private async Task PruefeInstrumententypIds(IEnumerable<int> ids)
    {
        var distinct = ids.Distinct().ToList();
        var gefunden = await db.Instrumententypen.Where(i => distinct.Contains(i.Id)).Select(i => i.Id).ToListAsync();
        var fehlend = distinct.Except(gefunden).ToList();
        if (fehlend.Count > 0) throw HttpFehler.Ungueltig($"Instrumententyp {fehlend[0]} existiert nicht");
    }

    /// Dieselbe Vorabpruefung fuer die Vortragsart - und zusaetzlich die KATEGORIE: Ohne sie
    /// liesse sich hier jeder beliebige Stammdatenwert eintragen (eine Jackengroesse als
    /// Vortragsart), der Fremdschluessel allein merkt das nicht. `null` ist erlaubt und
    /// heisst "keine Vortragsart hinterlegt".
    private async Task PruefeVortragsart(int? id)
    {
        if (id is not { } wertId) return;
        var passt = await db.StammdatenWerte.AnyAsync(w => w.Id == wertId && w.Kategorie.Key == "vortragsarten");
        if (!passt) throw HttpFehler.Ungueltig($"Vortragsart {wertId} existiert nicht");
    }

    protected override TerminartDto Zu(Terminart t) => new(
        t.Id, t.Wert, t.Sortierung, t.Aktiv, t.PreisvorschlagCent, t.FuerStatistik, t.VortragsartId,
        t.TerminartMindestbesetzung.Select(z => new MindestbesetzungZeileDto(z.Id, z.TerminartId, z.InstrumententypId, z.Stimme, z.Anzahl)).ToList());

    /// TerminartMindestbesetzung ist ein eigenstaendiges Entity mit eigener Id und einer
    /// echten Fremdschluessel-Spalte; die Zeilen lassen sich direkt anlegen, ohne die
    /// referenzierten Instrumententypen erst zu laden.
    protected override Terminart Auf(CreateTerminartDto dto)
    {
        var t = new Terminart
        {
            Wert = dto.Wert, PreisvorschlagCent = dto.PreisvorschlagCent,
            FuerStatistik = dto.FuerStatistik ?? true, VortragsartId = dto.VortragsartId,
        };
        foreach (var z in dto.Mindestbesetzung)
            t.TerminartMindestbesetzung.Add(new TerminartMindestbesetzung
            { InstrumententypId = z.InstrumententypId, Stimme = z.Stimme, Anzahl = z.Anzahl });
        return t;
    }

    /// Die Mindestbesetzung wird als Ganzes ersetzt, nicht zeilenweise gepflegt. Die alten
    /// Zeilen muessen ueber `RemoveRange` weg: Ein blosses `Clear()` der Navigation setzte
    /// ihren Pflicht-Fremdschluessel auf null und scheiterte beim Speichern.
    protected override Task Uebernehmen(Terminart t, UpdateTerminartDto dto)
    {
        if (dto.Wert.Gesetzt) t.Wert = dto.Wert.Wert!; // FeldMindestlaenge garantiert: nicht null
        if (dto.PreisvorschlagCent.Gesetzt) t.PreisvorschlagCent = dto.PreisvorschlagCent.Wert;
        if (dto.Aktiv is { Gesetzt: true, Wert: not null }) t.Aktiv = dto.Aktiv.Wert.Value;
        if (dto.FuerStatistik is { Gesetzt: true, Wert: not null }) t.FuerStatistik = dto.FuerStatistik.Wert.Value;
        // Ohne `Wert: not null`-Pruefung: Ein gesetztes Feld mit null loescht die Zuordnung.
        if (dto.VortragsartId.Gesetzt) t.VortragsartId = dto.VortragsartId.Wert;
        if (dto.Mindestbesetzung is { Gesetzt: true, Wert: not null })
        {
            db.TerminartMindestbesetzungen.RemoveRange(t.TerminartMindestbesetzung);
            t.TerminartMindestbesetzung.Clear();
            foreach (var z in dto.Mindestbesetzung.Wert)
                t.TerminartMindestbesetzung.Add(new TerminartMindestbesetzung
                { InstrumententypId = z.InstrumententypId, Stimme = z.Stimme, Anzahl = z.Anzahl });
        }
        return Task.CompletedTask;
    }
}
