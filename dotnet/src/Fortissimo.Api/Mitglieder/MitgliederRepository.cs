using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared.Mitglieder;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Mitglieder;

public sealed class MitgliederRepository(FortissimoDbContext db)
{
    /// Aemter und Probenreihen kommen immer mit: Beide stehen in jeder Antwort des Moduls,
    /// und ohne Include waeren die Listen still leer statt sichtbar falsch.
    public Task<List<Mitglied>> FindAll() =>
        MitZuordnungen(db.Mitglieder.AsNoTracking()).OrderBy(m => m.Nachname).ThenBy(m => m.Vorname).ToListAsync();

    public Task<Mitglied?> FindById(int id) =>
        MitZuordnungen(db.Mitglieder).SingleOrDefaultAsync(m => m.Id == id);

    private static IQueryable<Mitglied> MitZuordnungen(IQueryable<Mitglied> quelle) =>
        quelle.Include(m => m.MitgliedAmt).Include(m => m.MitgliedProbenreihe);

    /// Welche der Ids KEIN Amt sind - also kein Stammdatenwert der Kategorie "aemter".
    /// Ohne diese Pruefung ergaebe eine erfundene Id eine Fremdschluessel-Verletzung als
    /// 500 statt einer verstaendlichen 400; eine Id aus einer FALSCHEN Kategorie (etwa ein
    /// Register) kaeme sogar stillschweigend durch.
    public async Task<List<int>> FehlendeAemter(IEnumerable<int> ids)
    {
        var gesucht = ids.Distinct().ToList();
        var gefunden = await db.StammdatenWerte
            .Where(w => gesucht.Contains(w.Id) && w.Kategorie.Key == Aemterkategorie)
            .Select(w => w.Id).ToListAsync();
        return gesucht.Except(gefunden).ToList();
    }

    public async Task<List<int>> FehlendeProbenreihen(IEnumerable<int> ids)
    {
        var gesucht = ids.Distinct().ToList();
        var gefunden = await db.Probenreihen.Where(p => gesucht.Contains(p.Id)).Select(p => p.Id).ToListAsync();
        return gesucht.Except(gefunden).ToList();
    }

    /// Der Schluessel der Stammdatenkategorie, in der die Aemter stehen (siehe Seed.cs).
    public const string Aemterkategorie = "aemter";

    public async Task<Mitglied> Create(CreateMitgliedDto dto)
    {
        var m = new Mitglied
        {
            Mitgliedsnummer = dto.Mitgliedsnummer,
            AnredeId = dto.AnredeId,
            Vorname = dto.Vorname,
            Nachname = dto.Nachname,
            GeschlechtId = dto.GeschlechtId,
            Geburtsdatum = dto.Geburtsdatum,
            Strasse = dto.Strasse,
            Plz = dto.Plz,
            Ort = dto.Ort,
            Telefon = dto.Telefon,
            Email = dto.Email,
            MitgliedsstatusId = dto.MitgliedsstatusId!.Value, // [Required] hat das schon geprueft
            Eintrittsdatum = dto.Eintrittsdatum,
            Austrittsdatum = dto.Austrittsdatum,
            RegisterId = dto.RegisterId,
            // Der Verein besteht ueberwiegend aus aktiven Musikern - ein neues Mitglied
            // soll nicht stillschweigend aus allen Spielterminen fallen.
            NimmtAnSpielterminenTeil = dto.NimmtAnSpielterminenTeil ?? true,
            JackengroesseId = dto.JackengroesseId,
            HosengroesseId = dto.HosengroesseId,
        };
        foreach (var amtId in (dto.AmtIds ?? []).Distinct()) m.MitgliedAmt.Add(new MitgliedAmt { AmtId = amtId });
        foreach (var reiheId in (dto.ProbenreihenIds ?? []).Distinct())
            m.MitgliedProbenreihe.Add(new MitgliedProbenreihe { ProbenreiheId = reiheId });
        db.Mitglieder.Add(m);
        await db.SaveChangesAsync();
        return m;
    }

    // Die nullbaren Spalten bleiben ueber `Feld&lt;T&gt;` loeschbar - anders als Vorname/
    // Nachname/MitgliedsstatusId/IstAusbilder/NimmtAnSpielterminenTeil, die
    // `[FeldMindestlaenge]`/`[FeldPflicht]` schon vor Erreichen dieser Methode ablehnen
    // (siehe UpdateMitgliedDto).
    public async Task<Mitglied> Update(int id, UpdateMitgliedDto dto)
    {
        var m = await db.Mitglieder.SingleAsync(x => x.Id == id);
        if (dto.Mitgliedsnummer.Gesetzt) m.Mitgliedsnummer = dto.Mitgliedsnummer.Wert;
        if (dto.AnredeId.Gesetzt) m.AnredeId = dto.AnredeId.Wert;
        if (dto.Vorname.Gesetzt) m.Vorname = dto.Vorname.Wert!;
        if (dto.Nachname.Gesetzt) m.Nachname = dto.Nachname.Wert!;
        if (dto.GeschlechtId.Gesetzt) m.GeschlechtId = dto.GeschlechtId.Wert;
        if (dto.Geburtsdatum.Gesetzt) m.Geburtsdatum = dto.Geburtsdatum.Wert;
        if (dto.Strasse.Gesetzt) m.Strasse = dto.Strasse.Wert;
        if (dto.Plz.Gesetzt) m.Plz = dto.Plz.Wert;
        if (dto.Ort.Gesetzt) m.Ort = dto.Ort.Wert;
        if (dto.Telefon.Gesetzt) m.Telefon = dto.Telefon.Wert;
        if (dto.Email.Gesetzt) m.Email = dto.Email.Wert;
        if (dto.MitgliedsstatusId.Gesetzt) m.MitgliedsstatusId = dto.MitgliedsstatusId.Wert!.Value;
        if (dto.Eintrittsdatum.Gesetzt) m.Eintrittsdatum = dto.Eintrittsdatum.Wert;
        if (dto.Austrittsdatum.Gesetzt) m.Austrittsdatum = dto.Austrittsdatum.Wert;
        if (dto.RegisterId.Gesetzt) m.RegisterId = dto.RegisterId.Wert;
        if (dto.AmtIds is { Gesetzt: true, Wert: not null })
            Gleichziehen(m.MitgliedAmt, dto.AmtIds.Wert, z => z.AmtId, id => new MitgliedAmt { AmtId = id });
        if (dto.ProbenreihenIds is { Gesetzt: true, Wert: not null })
            Gleichziehen(m.MitgliedProbenreihe, dto.ProbenreihenIds.Wert, z => z.ProbenreiheId,
                id => new MitgliedProbenreihe { ProbenreiheId = id });
        if (dto.JackengroesseId.Gesetzt) m.JackengroesseId = dto.JackengroesseId.Wert;
        if (dto.HosengroesseId.Gesetzt) m.HosengroesseId = dto.HosengroesseId.Wert;
        if (dto.NimmtAnSpielterminenTeil.Gesetzt) m.NimmtAnSpielterminenTeil = dto.NimmtAnSpielterminenTeil.Wert!.Value;
        await db.SaveChangesAsync();
        return m;
    }

    /// Bringt eine Zuordnungsliste auf den gewuenschten Stand, ohne die Zeilen anzufassen,
    /// die ohnehin bleiben: entfernen, was nicht mehr drin ist, hinzufuegen, was fehlt.
    ///
    /// **Nicht Leeren und neu Anlegen**, obwohl das kuerzer waere: Das zoege fuer jede
    /// unveraenderte Zuordnung ein DELETE samt INSERT nach sich, vergaebe neue Ids und
    /// liefe bei der Unique-Bedingung (mitgliedId, amtId) in dieselbe Reihenfolgefalle, die
    /// bei den Vortragsarten des Instrumententyps schon einmal die ganze Zuordnung
    /// verschluckt hat (siehe InstrumententypenService.Uebernehmen).
    private static void Gleichziehen<T>(ICollection<T> vorhanden, List<int> gewuenscht,
        Func<T, int> schluessel, Func<int, T> erzeuge)
    {
        var ziel = gewuenscht.Distinct().ToList();
        foreach (var weg in vorhanden.Where(z => !ziel.Contains(schluessel(z))).ToList()) vorhanden.Remove(weg);
        foreach (var neu in ziel.Where(id => vorhanden.All(z => schluessel(z) != id))) vorhanden.Add(erzeuge(neu));
    }
}
