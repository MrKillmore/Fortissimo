using Fortissimo.Data;
using Fortissimo.Shared;
using Fortissimo.Shared.Vereinsdaten;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Vereinsdaten;

public sealed class VereinsdatenRepository(FortissimoDbContext db)
{
    /// Genau ein Datensatz - die Kennung ist fest.
    private const int EinzigeId = 1;

    public Task<Fortissimo.Data.Entitaeten.Vereinsdaten?> Finde() =>
        db.Vereinsdaten.SingleOrDefaultAsync(v => v.Id == EinzigeId);

    public async Task<Fortissimo.Data.Entitaeten.Vereinsdaten> Erstelle(string name)
    {
        var v = new Fortissimo.Data.Entitaeten.Vereinsdaten { Id = EinzigeId, Name = name, AktualisiertAm = DateTime.UtcNow };
        db.Vereinsdaten.Add(v);
        await db.SaveChangesAsync();
        return v;
    }

    // Titel (Pflichttext) und UmsatzsteuerProzent lassen sich nicht auf null setzen (siehe
    // UpdateVereinsdatenDto); Kleinunternehmer ignoriert ein explizites null (wie
    // Musikstuecke.Repertoire); alle uebrigen Felder sind echte Nullable-Spalten und werden
    // auch bei explizitem null uebernommen (geloescht).
    public async Task<Fortissimo.Data.Entitaeten.Vereinsdaten> Aktualisiere(UpdateVereinsdatenDto dto)
    {
        var v = await db.Vereinsdaten.SingleAsync(x => x.Id == EinzigeId);
        if (dto.Name.Gesetzt) v.Name = dto.Name.Wert!;
        if (dto.Strasse.Gesetzt) v.Strasse = dto.Strasse.Wert;
        if (dto.Plz.Gesetzt) v.Plz = dto.Plz.Wert;
        if (dto.Ort.Gesetzt) v.Ort = dto.Ort.Wert;
        if (dto.Telefon.Gesetzt) v.Telefon = dto.Telefon.Wert;
        if (dto.Email.Gesetzt) v.Email = dto.Email.Wert;
        if (dto.Webseite.Gesetzt) v.Webseite = dto.Webseite.Wert;
        if (dto.Steuernummer.Gesetzt) v.Steuernummer = dto.Steuernummer.Wert;
        if (dto.UstIdNr.Gesetzt) v.UstIdNr = dto.UstIdNr.Wert;
        if (dto.Kleinunternehmer is { Gesetzt: true, Wert: not null }) v.Kleinunternehmer = dto.Kleinunternehmer.Wert.Value;
        if (dto.UmsatzsteuerProzent.Gesetzt) v.UmsatzsteuerProzent = dto.UmsatzsteuerProzent.Wert!.Value;
        if (dto.BankName.Gesetzt) v.BankName = dto.BankName.Wert;
        if (dto.Iban.Gesetzt) v.Iban = dto.Iban.Wert;
        if (dto.Bic.Gesetzt) v.Bic = dto.Bic.Wert;
        if (dto.VertretenDurch.Gesetzt) v.VertretenDurch = dto.VertretenDurch.Wert;
        if (dto.Druckfusszeile.Gesetzt) v.Druckfusszeile = dto.Druckfusszeile.Wert;
        if (dto.LogoDateianhangId.Gesetzt) v.LogoDateianhangId = dto.LogoDateianhangId.Wert;
        v.AktualisiertAm = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return v;
    }

    public Task<List<Fortissimo.Data.Entitaeten.Druckvorlage>> AlleDruckvorlagen() => db.Druckvorlagen.AsNoTracking().ToListAsync();

    /// Die Vorlage einer einzelnen Dokumentart - null, wenn fuer diese Art noch nichts
    /// gepflegt ist.
    public Task<Fortissimo.Data.Entitaeten.Druckvorlage?> FindeVorlage(Dokumentart dokumentart) =>
        db.Druckvorlagen.AsNoTracking().SingleOrDefaultAsync(d => d.Dokumentart == dokumentart);

    /// Upsert nach dem projektweiten Feld&lt;T&gt;-Muster (siehe UpdateDruckvorlageDto):
    /// ein weggelassenes Feld bleibt beim Anlegen null und beim Aendern unangetastet, statt
    /// bei jedem Aufruf ueberschrieben zu werden.
    public async Task<Fortissimo.Data.Entitaeten.Druckvorlage> SpeichereVorlage(Dokumentart dokumentart, UpdateDruckvorlageDto dto)
    {
        var v = await db.Druckvorlagen.SingleOrDefaultAsync(d => d.Dokumentart == dokumentart);
        if (v is null)
        {
            v = new Fortissimo.Data.Entitaeten.Druckvorlage
            {
                Dokumentart = dokumentart,
                Einleitung = dto.Einleitung is { Gesetzt: true } ? dto.Einleitung.Wert : null,
                Schluss = dto.Schluss is { Gesetzt: true } ? dto.Schluss.Wert : null,
                MailBetreff = dto.MailBetreff is { Gesetzt: true } ? dto.MailBetreff.Wert : null,
                MailText = dto.MailText is { Gesetzt: true } ? dto.MailText.Wert : null,
            };
            db.Druckvorlagen.Add(v);
        }
        else
        {
            if (dto.Einleitung.Gesetzt) v.Einleitung = dto.Einleitung.Wert;
            if (dto.Schluss.Gesetzt) v.Schluss = dto.Schluss.Wert;
            if (dto.MailBetreff.Gesetzt) v.MailBetreff = dto.MailBetreff.Wert;
            if (dto.MailText.Gesetzt) v.MailText = dto.MailText.Wert;
        }
        await db.SaveChangesAsync();
        return v;
    }
}
