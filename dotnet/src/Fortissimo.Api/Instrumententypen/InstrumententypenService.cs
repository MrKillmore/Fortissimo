using Fortissimo.Api.Common;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared.Instrumententypen;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Instrumententypen;

public sealed class InstrumententypenService(InstrumententypenRepository repository, FortissimoDbContext db)
    : BaseService<Instrumententyp, InstrumententypDto, CreateInstrumententypDto, UpdateInstrumententypDto, int>(repository)
{
    protected override string Bezeichnung => "Instrumententyp";

    public override async Task<InstrumententypDto> Create(CreateInstrumententypDto dto)
    {
        await PruefeVortragsartIds(dto.VortragsartIds);
        return await base.Create(dto);
    }

    public override async Task<InstrumententypDto> Update(int id, UpdateInstrumententypDto dto)
    {
        if (dto.VortragsartIds is { Gesetzt: true, Wert: not null })
            await PruefeVortragsartIds(dto.VortragsartIds.Wert);
        return await base.Update(id, dto);
    }

    /// Vorabpruefung, damit eine erfundene Vortragsart-Id eine 400-Meldung ergibt
    /// statt einer Fremdschluessel-Verletzung als 500.
    private async Task PruefeVortragsartIds(List<int> ids)
    {
        var distinct = ids.Distinct().ToList();
        var gefunden = await db.StammdatenWerte.Where(w => distinct.Contains(w.Id)).Select(w => w.Id).ToListAsync();
        var fehlend = distinct.Except(gefunden).ToList();
        if (fehlend.Count > 0) throw HttpFehler.Ungueltig($"Vortragsart {fehlend[0]} existiert nicht");
    }

    protected override InstrumententypDto Zu(Instrumententyp i) => new(
        i.Id, i.Wert, i.Sortierung, i.Aktiv,
        i.Vortragsart.Select(v => new VortragsartZeileDto(i.Id, v.Id)).ToList());

    protected override Instrumententyp Auf(CreateInstrumententypDto dto)
    {
        var i = new Instrumententyp { Wert = dto.Wert, Sortierung = dto.Sortierung ?? 0 };
        foreach (var vid in dto.VortragsartIds.Distinct()) i.Vortragsart.Add(VortragsartStub(vid));
        return i;
    }

    protected override Task Uebernehmen(Instrumententyp i, UpdateInstrumententypDto dto)
    {
        if (dto.Wert.Gesetzt) i.Wert = dto.Wert.Wert!; // FeldMindestlaenge garantiert: nicht null
        if (dto.Sortierung is { Gesetzt: true, Wert: not null }) i.Sortierung = dto.Sortierung.Wert.Value;
        if (dto.Aktiv is { Gesetzt: true, Wert: not null }) i.Aktiv = dto.Aktiv.Wert.Value;
        if (dto.VortragsartIds is { Gesetzt: true, Wert: not null })
        {
            // Entfernen+Hinzufuegen statt Clear()+erneutem Add: EF Core verrechnet ein
            // Clear() gefolgt vom Wiederhinzufuegen derselben Skip-Navigation-Elemente in
            // einem einzigen SaveChanges nicht zuverlaessig (empirisch: die Zuordnung ging
            // komplett verloren, auch fuer Ids, die vorher und nachher gleich waren).
            var neueIds = dto.VortragsartIds.Wert.Distinct().ToList();
            foreach (var alt in i.Vortragsart.Where(v => !neueIds.Contains(v.Id)).ToList()) i.Vortragsart.Remove(alt);
            foreach (var vid in neueIds.Where(vid => i.Vortragsart.All(v => v.Id != vid))) i.Vortragsart.Add(VortragsartStub(vid));
        }
        return Task.CompletedTask;
    }

    /// Die Zuordnung Instrumententyp-Vortragsart ist eine reine Skip-Navigation ohne eigenes
    /// CLR-Entity; EF schreibt die Zuordnungstabelle nur ueber die Navigation. Ids, die
    /// `PruefeVortragsartIds` schon bestaetigt hat, werden als Stub angehaengt statt
    /// komplett geladen - das spart eine zweite Abfrage derselben Zeilen.
    private StammdatenWert VortragsartStub(int id)
    {
        var verfolgt = db.StammdatenWerte.Local.FirstOrDefault(w => w.Id == id);
        if (verfolgt is not null) return verfolgt;
        var stub = new StammdatenWert { Id = id };
        db.Attach(stub);
        return stub;
    }
}
