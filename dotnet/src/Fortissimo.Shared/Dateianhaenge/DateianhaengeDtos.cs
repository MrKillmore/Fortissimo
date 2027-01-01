using System.ComponentModel.DataAnnotations;
using Fortissimo.Shared.Json;

namespace Fortissimo.Shared.Dateianhaenge;

/// Eine Verknuepfung der Datei mit einem Datensatz. Traegt ihre eigene Id, damit sie sich
/// einzeln wieder loesen laesst - `DELETE /dateianhaenge/{id}/verknuepfungen/{verknuepfungId}`.
public sealed record VerknuepfungZeileDto(int Id, string EntityType, int EntityId);

/// **`EntityType`/`EntityId` gibt es seit v3.1.0 nicht mehr als Felder** - an ihre Stelle
/// tritt die Liste `Verknuepfungen`, weil dieselbe Datei an mehreren Datensaetzen haengen
/// kann. Eine leere Liste heisst: freier Ablagebereich.
public sealed record DateianhangDto(
    int Id, string Dateiname, string MimeType, int GroesseBytes, string StorageKey, int KategorieId,
    int? HochgeladenVonUserId, DateTime HochgeladenAm, List<VerknuepfungZeileDto> Verknuepfungen);

/// Bindet ueber [FromForm]: anders als bei [FromBody] baut der ComplexObjectModelBinder
/// hier immer eine Instanz, ein Null-Check auf dem DTO selbst ist nicht noetig.
/// `KategorieId` ist bewusst `int?` mit [Required] statt eines einfachen `int` - bei `int`
/// liesse sich ein fehlendes Formularfeld nicht von einer angegebenen 0 unterscheiden.
public sealed class CreateDateianhangDto
{
    [Required(ErrorMessage = "Kategorie ist erforderlich")]
    public int? KategorieId { get; set; }

    /// Optional: Woran die Datei gleich beim Hochladen haengen soll. Angegeben wird genau
    /// EIN Datensatz - weitere Verknuepfungen kommen ueber
    /// `POST /dateianhaenge/{id}/verknuepfungen` dazu. Beides weggelassen legt die Datei im
    /// freien Ablagebereich ab.
    public string? EntityType { get; set; }
    public int? EntityId { get; set; }
}

/// Rumpf von `POST /dateianhaenge/{id}/verknuepfungen`: haengt eine schon abgelegte Datei
/// zusaetzlich an einen weiteren Datensatz.
public sealed class CreateVerknuepfungDto
{
    [Required(ErrorMessage = "entityType ist erforderlich")]
    [MinLength(1, ErrorMessage = "entityType darf nicht leer sein")]
    public string? EntityType { get; set; }

    [Required(ErrorMessage = "entityId ist erforderlich")]
    public int? EntityId { get; set; }
}

public sealed class ListDateianhaengeQueryDto
{
    public string? EntityType { get; set; }
    public int? EntityId { get; set; }
    public int? KategorieId { get; set; }
    public bool? NurFreie { get; set; }
}

/// Was sich an einem abgelegten Anhang nachtraeglich aendern laesst: sein Name und die
/// Kategorie, unter der er einsortiert ist.
///
/// **Was ausdruecklich NICHT dazugehoert:** MimeType, Groesse und StorageKey beschreiben
/// die gespeicherten Bytes und waeren ohne neue Datei eine Luege. Die Verknuepfungen haben
/// seit v3.1.0 eigene Endpunkte - Anhaengen und Loesen sind eigene Vorgaenge mit eigenen
/// Regeln (siehe ValidiereEntityReferenz), nicht das Pflegen von Metadaten.
///
/// Anders als `CreateDateianhangDto` ueber [FromBody], nicht [FromForm]: Hier geht keine
/// Datei mit, nur zwei Felder.
public sealed class UpdateDateianhangDto
{
    [FeldMindestlaenge(1, ErrorMessage = "Dateiname darf nicht leer sein")]
    public Feld<string> Dateiname { get; set; }

    [FeldPflicht<int?>(ErrorMessage = "Kategorie darf nicht auf null gesetzt werden")]
    public Feld<int?> KategorieId { get; set; }
}

/// Rumpf von `PATCH /dateianhaenge/kategorie`: setzt bei MEHREREN Anhaengen dieselbe
/// Kategorie.
///
/// **Warum ein eigener Endpunkt und nicht n einzelne PATCHes** (Wunsch des Nutzers vom
/// 2026-09-20, "mehrere Saetze markieren, um die Kategorie fuer mehrere Eintraege
/// anzupassen"): Wer im Dateibrowser vierzig Notendateien umsortiert, erzeugte sonst
/// vierzig Anfragen und vierzig Zeilen im Ereignisprotokoll - das Protokoll soll Vorgaenge
/// festhalten, nicht Einzelanfragen. Ausserdem ist die Kategorie hier EINMAL geprueft und
/// nicht vierzigmal.
public sealed class SammelKategorieDto
{
    [Required(ErrorMessage = "IDs sind erforderlich")]
    [MinLength(1, ErrorMessage = "Es muss mindestens eine Datei angegeben sein")]
    [ArrayEindeutig]
    public List<int> Ids { get; set; } = null!;

    /// `int?` mit [Required] statt `int`: Bei `int` liesse sich ein fehlendes Feld nicht
    /// von einer angegebenen 0 unterscheiden - dieselbe Begruendung wie bei
    /// `CreateDateianhangDto.KategorieId`.
    [Required(ErrorMessage = "Kategorie ist erforderlich")]
    public int? KategorieId { get; set; }
}

/// Rumpf von `POST /dateianhaenge/loeschen`. **POST, nicht DELETE**: Ein Rumpf an einer
/// DELETE-Anfrage ist zwar nicht verboten, wird aber von Zwischenstellen unterschiedlich
/// behandelt und von `HttpClient.DeleteAsync` gar nicht erst angeboten.
public sealed class SammelLoeschenDto
{
    [Required(ErrorMessage = "IDs sind erforderlich")]
    [MinLength(1, ErrorMessage = "Es muss mindestens eine Datei angegeben sein")]
    [ArrayEindeutig]
    public List<int> Ids { get; set; } = null!;
}

/// Was eine Sammelaktion ausgerichtet hat - die Oberflaeche sagt es dem Benutzer weiter
/// ("12 Dateien umsortiert"). Eine Zahl statt einer Liste: Was im Einzelnen geschah, steht
/// in der Liste, die danach neu geladen wird.
public sealed record SammelErgebnisDto(int Anzahl);
