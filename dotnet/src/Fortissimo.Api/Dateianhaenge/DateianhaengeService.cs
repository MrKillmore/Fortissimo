using Fortissimo.Api.Common;
using Fortissimo.Api.Storage;
using Fortissimo.Data;
using Microsoft.EntityFrameworkCore;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared.Dateianhaenge;
using Microsoft.AspNetCore.Http;

namespace Fortissimo.Api.Dateianhaenge;

public sealed class DateianhaengeService(DateianhaengeRepository repository, IStorage storage, Konfiguration konfig,
    FortissimoDbContext db)
{
    /// Woran sich eine Datei haengen laesst. **"Dateianhang" steht hier bewusst nicht** -
    /// eine Datei an eine Datei zu haengen ergaebe keinen Gegenstand und liesse Kreise zu
    /// (ausdrueckliche Vorgabe des Nutzers vom 2026-09-15: "ausser natuerlich mit sich
    /// selbst"). Ebenso wenig stehen hier reine Zuordnungstabellen, technische Tabellen
    /// (Protokoll, Token, Push-Abo) und Benutzerkonten.
    ///
    /// **Spielauftrag und Rechnung sind seit v3.1.0 wieder dabei.** Sie standen bis zum
    /// 2026-08-31 in der Liste und flogen heraus, weil ihre PDFs in der Kundenakte
    /// auffindbar bleiben sollten - mit einem einzelnen Entitaetsbezug war das ein
    /// Entweder-oder. Seit eine Datei an MEHREREN Datensaetzen haengen kann, ist es keines
    /// mehr: Das Rechnungs-PDF haengt am Vorgang UND beim Kunden.
    ///
    /// Jeder neue Wert braucht drei Ergaenzungsstellen: diese Liste, die Aufloesung im
    /// Dateibrowser (`Seiten/Verwaltung/Dateien.razor.cs`) und einen Test.
    private const string VereinsdatenEntityType = "Vereinsdaten";

    public static readonly string[] ErlaubteEntityTypes =
    [
        "Mitglied", "Musikstueck", "Ausruestungsgegenstand", "Termin", "Kunde", "Instrumententyp",
        "Probenreihe", "Einzelprobe", "Terminart", VereinsdatenEntityType, "Spielauftrag", "Rechnung",
    ];

    public async Task<List<DateianhangDto>> List(ListDateianhaengeQueryDto filter) =>
        (await repository.FindMany(filter)).Select(Zu).ToList();

    public async Task<DateianhangDto> FindById(int id) => Zu(await FindeOderWirf(id));

    /// Absichtlich KEINE Umlaut-Reparatur am Dateinamen: `IFormFile.FileName` kommt bereits
    /// korrekt als UTF-8 an, eine latin1-Ruecksetzung wuerde gueltige Namen zerstoeren.
    public async Task<DateianhangDto> Upload(IFormFile datei, CreateDateianhangDto dto, int hochgeladenVonUserId)
    {
        var mimeType = string.IsNullOrEmpty(datei.ContentType) ? "application/octet-stream" : datei.ContentType;
        await using var inhalt = datei.OpenReadStream();
        return await SpeichereKern(datei.FileName, mimeType, inhalt, datei.Length, dto, hochgeladenVonUserId);
    }

    /// Legt ein von der Anwendung selbst erzeugtes Dokument ab, ohne den Umweg ueber
    /// <see cref="IFormFile"/> - fuer PDFs, die serverseitig entstehen (Spielauftrag,
    /// Rechnung) statt von einem Client hochgeladen zu werden.
    public async Task<DateianhangDto> UploadBytes(string dateiname, string mimeType, byte[] inhalt, CreateDateianhangDto dto, int hochgeladenVonUserId)
    {
        using var stream = new MemoryStream(inhalt);
        return await SpeichereKern(dateiname, mimeType, stream, inhalt.LongLength, dto, hochgeladenVonUserId);
    }

    private async Task<DateianhangDto> SpeichereKern(string dateiname, string mimeType, Stream inhalt, long laenge, CreateDateianhangDto dto, int hochgeladenVonUserId)
    {
        ValidiereEntityReferenz(dto.EntityType, dto.EntityId);

        // Kestrel und FormOptions lassen (Aufschlag fuer die uebrigen Formularfelder, siehe
        // Program.cs) mehr durch als konfiguriert - die exakte Grenze gilt erst hier.
        if (laenge > konfig.MaxUploadBytes)
            throw HttpFehler.ZuGross($"Datei ist zu groß (maximal {konfig.MaxUploadMb} MB)");

        var storageKey = DateiSchluessel.Erzeuge(dateiname);
        await storage.Upload(storageKey, inhalt, laenge, mimeType);

        var eintrag = new Dateianhang
        {
            Dateiname = dateiname,
            MimeType = mimeType,
            GroesseBytes = (int)laenge,
            StorageKey = storageKey,
            KategorieId = dto.KategorieId!.Value,
            HochgeladenVonUserId = hochgeladenVonUserId,
        };
        // Der Bezug aus dem Upload wird die ERSTE Verknuepfung - weitere kommen ueber
        // Verknuepfe() dazu. Ohne Angabe bleibt die Liste leer: freier Ablagebereich.
        if (dto.EntityType is not null && dto.EntityId is not null)
            eintrag.Verknuepfungen.Add(new DateianhangVerknuepfung { EntityType = dto.EntityType, EntityId = dto.EntityId.Value });
        return Zu(await repository.Create(eintrag));
    }

    /// Liest direkt in `ziel` (typischerweise `HttpResponse.Body`) - kein Puffern der
    /// gesamten Datei (siehe IStorage.Lade).
    public Task Herunterladen(string storageKey, Stream ziel) => storage.Lade(storageKey, ziel);

    /// Loescht den Anhang - und mit ihm die Rechnung oder den Spielauftrag, der daran haengt.
    ///
    /// Ohne das bliebe der Datensatz samt Status am Termin stehen (die Datenbank setzt nur
    /// `dateianhangId` auf null, `OnDelete: SetNull`). Weil je Termin nur EINE Rechnung und
    /// EIN Spielauftrag existieren duerfen, waere der Platz damit dauerhaft besetzt: Ein
    /// neuer liesse sich nie mehr erzeugen, obwohl das Dokument weg ist. Genau so gemeldet
    /// vom Nutzer am 2026-09-17.
    ///
    /// Die Regel gilt in beide Richtungen - `RechnungenService.Delete` und
    /// `SpielauftraegeService.Delete` nehmen umgekehrt die Datei mit. Wer eines von beidem
    /// loescht, loescht beides; das ist leichter zu merken als zwei Sonderfaelle.
    public async Task Delete(int id)
    {
        var eintrag = await FindeOderWirf(id);

        // Erst die abhaengigen Datensaetze, dann die Datei: Andersherum stuende bei einem
        // Fehler in der Mitte ein Datensatz ohne Dokument da - und genau der Zustand ist
        // der gemeldete Fehler.
        // Die Datenbankschritte in einer Klammer. Bis v3.1.36 hatte diese Methode keine,
        // und die Reihenfolge allein verhinderte nur EINE Richtung: Fiel die Ablage in der
        // Mitte aus, war die Rechnung bereits endgueltig geloescht, waehrend Datei und
        // Dateizeile stehen blieben; schlug erst `repository.Delete` fehl, zeigte eine
        // Dateizeile auf ein Objekt, das es in der Ablage nicht mehr gab (Befund D-8).
        //
        // Der Griff in die Ablage steht ABSICHTLICH ausserhalb: Die Ablage kennt diese
        // Transaktion nicht und kann nicht zurueckgerollt werden. Er kommt deshalb zuletzt,
        // wenn in der Datenbank schon alles steht - dann ist der schlimmste Fall eine Datei,
        // die in der Ablage liegt und die niemand mehr sieht. Das ist Platz, kein halber
        // Zustand.
        await using var tx = await db.Database.BeginTransactionAsync();

        var rechnungen = await db.Rechnungen.Where(r => r.DateianhangId == id).ToListAsync();
        var auftraege = await db.Spielauftraege.Where(a => a.DateianhangId == id).ToListAsync();
        db.Rechnungen.RemoveRange(rechnungen);
        db.Spielauftraege.RemoveRange(auftraege);
        await repository.Delete(eintrag);

        await tx.CommitAsync();

        await storage.Loesche(eintrag.StorageKey);
    }

    /// Pflegt Name und Kategorie eines abgelegten Anhangs. Die Datei selbst bleibt, wo sie
    /// ist - der StorageKey wird nicht angefasst, ein umbenannter Anhang liegt weiterhin
    /// unter demselben Schluessel in der Ablage. Das ist Absicht: Der Schluessel ist eine
    /// interne Adresse, kein Name.
    ///
    /// Die Kategorie wird vorab geprueft, damit eine erfundene Id eine 400-Meldung ergibt
    /// statt einer Fremdschluessel-Verletzung als 500 - dieselbe Vorsorge wie in
    /// TerminartenService und InstrumententypenService.
    public async Task<DateianhangDto> Update(int id, UpdateDateianhangDto dto)
    {
        var eintrag = await FindeOderWirf(id);

        if (dto.KategorieId is { Gesetzt: true, Wert: not null } kategorie)
        {
            var gibtEs = await db.StammdatenWerte.AsNoTracking()
                .AnyAsync(w => w.Id == kategorie.Wert!.Value && w.Kategorie.Key == "dateikategorien");
            if (!gibtEs) throw HttpFehler.Ungueltig($"Dateikategorie {kategorie.Wert!.Value} existiert nicht");
            eintrag.KategorieId = kategorie.Wert!.Value;
        }

        if (dto.Dateiname.Gesetzt) eintrag.Dateiname = dto.Dateiname.Wert!.Trim();

        await repository.Speichere();
        return Zu(eintrag);
    }

    /// Setzt bei mehreren Anhaengen dieselbe Kategorie - der Sammelvorgang hinter der
    /// Mehrfachauswahl im Dateibrowser (Wunsch des Nutzers vom 2026-09-20).
    ///
    /// **Alles oder nichts.** Ist eine Id unbekannt, wirft die Methode 404, ehe sie etwas
    /// geaendert hat; eine unbekannte Kategorie ergibt 400. Ein Teilerfolg waere hier die
    /// schlechtere Zusage: Wer vierzig Dateien markiert hat, kann ihm nicht ansehen, welche
    /// zwanzig noch einmal anzufassen sind.
    ///
    /// Die Kategorie wird EINMAL geprueft, nicht je Datei - das ist der Unterschied zu n
    /// Aufrufen von <see cref="Update"/>, neben dem einen Protokolleintrag statt n.
    public async Task<SammelErgebnisDto> SetzeKategorie(SammelKategorieDto dto)
    {
        var gibtEs = await db.StammdatenWerte.AsNoTracking()
            .AnyAsync(w => w.Id == dto.KategorieId!.Value && w.Kategorie.Key == "dateikategorien");
        if (!gibtEs) throw HttpFehler.Ungueltig($"Dateikategorie {dto.KategorieId!.Value} existiert nicht");

        var eintraege = await FindeAlleOderWirf(dto.Ids);
        foreach (var eintrag in eintraege) eintrag.KategorieId = dto.KategorieId!.Value;

        await repository.Speichere();
        return new SammelErgebnisDto(eintraege.Count);
    }

    /// Loescht mehrere Anhaenge in einem Vorgang - mit allem, was <see cref="Delete"/>
    /// mitnimmt (Rechnung und Spielauftrag, die an der Datei haengen).
    ///
    /// **Erst pruefen, dann loeschen**: Die Vollstaendigkeitspruefung laeuft ueber die ganze
    /// Liste, bevor die erste Datei faellt. Ohne sie waere ein Tippfehler in der letzten Id
    /// eine 404 nach neununddreissig geloeschten Dateien - und Loeschen ist der eine
    /// Vorgang, den niemand zurueckholt.
    ///
    /// Danach Datei fuer Datei durch `Delete`, statt eine eigene Sammellogik zu schreiben:
    /// Die Reihenfolge aus Klammer, abhaengigen Datensaetzen und Ablage steht dort einmal,
    /// und sie ist der Teil, an dem schon einmal etwas schiefging (Befund D-8).
    public async Task<SammelErgebnisDto> LoescheMehrere(SammelLoeschenDto dto)
    {
        var eintraege = await FindeAlleOderWirf(dto.Ids);
        foreach (var eintrag in eintraege) await Delete(eintrag.Id);
        return new SammelErgebnisDto(eintraege.Count);
    }

    /// Holt alle Anhaenge einer Id-Liste und wirft 404, sobald einer fehlt - **bevor**
    /// irgendetwas geaendert wurde. Die Meldung nennt die fehlenden Ids, sonst bliebe dem
    /// Benutzer nur "eine davon".
    private async Task<List<Dateianhang>> FindeAlleOderWirf(List<int> ids)
    {
        var eintraege = new List<Dateianhang>();
        var fehlend = new List<int>();
        foreach (var id in ids)
        {
            if (await repository.FindById(id) is { } eintrag) eintraege.Add(eintrag);
            else fehlend.Add(id);
        }

        if (fehlend.Count > 0)
            throw HttpFehler.NichtGefunden(
                $"Dateianhang {string.Join(", ", fehlend)} existiert nicht");
        return eintraege;
    }

    /// Haengt eine schon abgelegte Datei zusaetzlich an einen weiteren Datensatz.
    ///
    /// Eine bereits bestehende Verknuepfung ergibt eine **409**, keine stille Wiederholung:
    /// Wer zweimal dasselbe anhaengt, hat sich vertan, und die Unique-Bedingung der Tabelle
    /// wuerde es ohnehin ablehnen - nur als 500 statt mit einem Satz, der es erklaert.
    public async Task<DateianhangDto> Verknuepfe(int id, CreateVerknuepfungDto dto)
    {
        var eintrag = await FindeOderWirf(id);
        ValidiereEntityReferenz(dto.EntityType, dto.EntityId);

        if (eintrag.Verknuepfungen.Any(v => v.EntityType == dto.EntityType && v.EntityId == dto.EntityId!.Value))
            throw HttpFehler.Konflikt("Die Datei hängt bereits an diesem Datensatz");

        eintrag.Verknuepfungen.Add(new DateianhangVerknuepfung
        {
            EntityType = dto.EntityType!,
            EntityId = dto.EntityId!.Value,
        });
        await repository.Speichere();
        return Zu(eintrag);
    }

    /// Loest eine einzelne Verknuepfung. Die **Datei selbst bleibt** - auch wenn es ihre
    /// letzte war; sie liegt dann im freien Ablagebereich. Loeschen ist ein eigener Vorgang
    /// mit eigenem Endpunkt, und ein Loesen soll nicht versehentlich Bytes vernichten.
    public async Task<DateianhangDto> Loese(int id, int verknuepfungId)
    {
        var eintrag = await FindeOderWirf(id);
        var verknuepfung = eintrag.Verknuepfungen.SingleOrDefault(v => v.Id == verknuepfungId)
            ?? throw HttpFehler.NichtGefunden($"Verknüpfung {verknuepfungId} gehört nicht zu Dateianhang {id}");

        eintrag.Verknuepfungen.Remove(verknuepfung);
        db.Remove(verknuepfung);
        await repository.Speichere();
        return Zu(eintrag);
    }

    /// <summary>Ensures that only the administrator changes files of the club data.</summary>
    /// <param name="ids">The attachments that are about to be changed.</param>
    /// <param name="zielEntityType">The entity type that a file is about to be linked to, if any.</param>
    /// <param name="istAdmin">Whether the current user is an administrator.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="HttpFehler">A non-administrator would change a file of the club data.</exception>
    public async Task VerlangeRechtAnVereinsdateien(IReadOnlyCollection<int> ids, string? zielEntityType, bool istAdmin)
    {
        if (istAdmin) return;

        // Auch das Logo gehoert zu den Vereinsdaten, selbst wenn die Datei nicht mit ihnen verknuepft ist.
        var betroffen = zielEntityType == VereinsdatenEntityType
            || await db.Vereinsdaten.AnyAsync(v => v.LogoDateianhangId != null && ids.Contains(v.LogoDateianhangId.Value))
            || await db.Set<DateianhangVerknuepfung>().AnyAsync(v => ids.Contains(v.DateianhangId) && v.EntityType == VereinsdatenEntityType);
        if (betroffen) throw HttpFehler.Verboten("Die Dateien der Vereinsdaten ändert nur der Administrator.");
    }

    private async Task<Dateianhang> FindeOderWirf(int id) =>
        await repository.FindById(id) ?? throw HttpFehler.NichtGefunden($"Dateianhang {id} existiert nicht");

    private static void ValidiereEntityReferenz(string? entityType, int? entityId)
    {
        if (entityType is null && entityId is null) return;
        if (entityType is null || entityId is null)
            throw HttpFehler.Ungueltig("entityType und entityId müssen zusammen angegeben werden");
        if (!ErlaubteEntityTypes.Contains(entityType))
            throw HttpFehler.Ungueltig($"Unbekannter entityType \"{entityType}\"");
    }

    private static DateianhangDto Zu(Dateianhang d) => new(
        d.Id, d.Dateiname, d.MimeType, d.GroesseBytes, d.StorageKey, d.KategorieId,
        d.HochgeladenVonUserId, d.HochgeladenAm,
        [.. d.Verknuepfungen.OrderBy(v => v.Id).Select(v => new VerknuepfungZeileDto(v.Id, v.EntityType, v.EntityId))]);
}
