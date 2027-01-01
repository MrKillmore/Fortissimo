using System.ComponentModel.DataAnnotations;
using Fortissimo.Shared.Json;

namespace Fortissimo.Shared.Mein;

/// Der eigene Bereich eines angemeldeten Mitglieds. Das Mitglied wird ausschliesslich aus
/// dem Token abgeleitet (`User.Nutzlast().Sub`), nie aus einem URL-Parameter - siehe
/// MeinService.MeinMitglied.
public sealed record MeinInstrumentenzuordnungDto(string Vortragsart, string Instrumententyp, int Stimme);

public sealed record MeinAusruestungDto(int Id, string Typ, string? Auspraegung, DateTime? Ausgabedatum);

public sealed record MeinKindDto(int Id, string Name);

/// `HatPushAbo` sagt, ob mindestens ein Geraet angemeldet ist - erst dann darf E-Mail
/// abgewaehlt werden.
public sealed record MeinProfilDto(
    int Id, string? Mitgliedsnummer, string Vorname, string Nachname, string? Strasse, string? Plz, string? Ort,
    string? Telefon, string? Email, string Mitgliedsstatus, DateTime? Eintrittsdatum, string? Register,
    string? Probenreihe, List<MeinInstrumentenzuordnungDto> Instrumentenzuordnungen, List<MeinAusruestungDto> Ausruestung,
    List<MeinKindDto> Kinder, bool BenachrichtigungPerEmail, bool HatPushAbo);

/// Alle fuenf Felder sind echte Nullable-Spalten bei `Mitglied` bis auf
/// `BenachrichtigungPerEmail` (NOT NULL) - deshalb dort `FeldPflicht`, die uebrigen vier
/// duerfen ueber `Feld&lt;T&gt;` auf null geloescht werden (Straße/PLZ/Ort/Telefon
/// entfernen, `Email` zusaetzlich mit Formatpruefung wenn gesetzt).
public sealed class UpdateProfilDto
{
    public Feld<string> Strasse { get; set; }
    public Feld<string> Plz { get; set; }
    public Feld<string> Ort { get; set; }
    public Feld<string> Telefon { get; set; }

    [FeldEmailOderNull]
    public Feld<string> Email { get; set; }

    [FeldPflicht<bool?>(ErrorMessage = "BenachrichtigungPerEmail darf nicht auf null gesetzt werden")]
    public Feld<bool?> BenachrichtigungPerEmail { get; set; }
}

public sealed record MeinTerminInfoDto(
    int Id, string Bezeichnung, DateTime Datum, string Terminart, string? Auftrittsort, string? AuftrittsortUhrzeit,
    string? Treffpunkt, string? TreffpunktUhrzeit, int? DauerGesamtMinuten, int? DauerAuftrittMinuten, string? Ablaufplan);

/// `FuerName` ist null, wenn es der eigene Termin ist, sonst der Name des Kindes.
/// `AntwortBis` ist der rohe Stichtag der Verwaltung (UTC-Mitternacht) - reine Anzeige,
/// siehe Antwortfrist.Stichtag. `AntwortMoeglich` vergleicht dagegen gegen das
/// normalisierte Tagesende des Stichtags, siehe Antwortfrist.Ende.
public sealed record MeinTerminDto(
    int ZusageId, ZusageStatus Status, int FuerMitgliedId, string? FuerName, DateTime AntwortBis,
    bool AntwortMoeglich, MeinTerminInfoDto Termin);

/// Bewusst ohne OFFEN, wie AntworteDto in ZusageAntwortDtos.cs: Eine gegebene Antwort
/// laesst sich aendern, nicht zuruecknehmen.
public sealed class UpdateMeineZusageDto
{
    [Required(ErrorMessage = "Status ist erforderlich")]
    [AllowedValues(ZusageStatus.ZUGESAGT, ZusageStatus.ABGESAGT, ErrorMessage = "Status muss ZUGESAGT oder ABGESAGT sein")]
    public ZusageStatus? Status { get; set; }
}

public sealed record MeineEinzelprobeDto(
    int Id, DateTime Datum, EinzelprobeStatus Status, string? AbweichenderProbenort,
    string? SonderausruestungsHinweis, string? Probenplan);

public sealed record MeineProbenDto(
    int Id, string Wert, int? Wochentag, string? Startzeit, string? Endzeit, string? Probenort,
    List<MeineEinzelprobeDto> Einzelproben);

public sealed record MeineNachrichtDto(int Id, string Betreff, string Text, DateTime CreatedAt, string Absender);

/// Bewusst schmal: nur Name und Register - die Empfaengerauswahl braucht nichts weiter,
/// und Adressen und Telefonnummern gehen ein Mitglied nichts an.
public sealed record MeinVerzeichnisRegisterDto(string Wert);

public sealed record MeinVerzeichnisEintragDto(int Id, string Vorname, string Nachname, MeinVerzeichnisRegisterDto? Register);

public sealed class CreateMeineNachrichtDto
{
    private string _betreff = null!;

    [Required(ErrorMessage = "Betreff ist erforderlich")]
    [MinLength(1, ErrorMessage = "Betreff darf nicht leer sein")]
    public string Betreff { get => _betreff; set => _betreff = value?.Trim()!; }

    private string _text = null!;

    [Required(ErrorMessage = "Text ist erforderlich")]
    [MinLength(1, ErrorMessage = "Text darf nicht leer sein")]
    public string Text { get => _text; set => _text = value?.Trim()!; }

    [Required(ErrorMessage = "Kanäle sind erforderlich")]
    [MinLength(1, ErrorMessage = "Mindestens ein Kanal ist erforderlich")]
    [ArrayEindeutig]
    public List<NachrichtKanal> Kanaele { get; set; } = null!;

    [Required(ErrorMessage = "Empfänger sind erforderlich")]
    [MinLength(1, ErrorMessage = "Mindestens ein Empfänger ist erforderlich")]
    [ArrayEindeutig]
    public List<int> EmpfaengerMitgliedIds { get; set; } = null!;
}

/// Die rohe `Nachricht`-Zeile nach dem Anlegen (Absender ist der angemeldete Benutzer).
/// Die Oberflaeche liest davon ohnehin nur `Id`.
public sealed record MeineGesendeteNachrichtDto(
    int Id, string Betreff, string Text, List<NachrichtKanal> Kanaele, int? ErstelltVonUserId, DateTime CreatedAt);

/// Ein Musikstueck, wie ein Mitglied es sieht - Titel, Herkunft und die Noten dazu.
///
/// **Warum ein eigener Vertrag und nicht `MusikstueckDto`** (Nutzer am 2026-09-19: "alle
/// Mitglieder lesenden Zugriff auf die Notendatenbank und auch die damit verbundenen
/// Dateien - allerdings duerfen die nichts hochladen"): Der Verwaltungsvertrag traegt
/// Felder, die niemanden ausserhalb angehen (`AltId`), und er waechst mit der Verwaltung
/// weiter. Ein eigener Vertrag macht sichtbar, was hier hinausgeht, statt es einer fremden
/// Aenderung zu ueberlassen.
public sealed record MeinMusikstueckDto(
    int Id, string Titel, string? Komponist, string? Arrangeur, string? Verlag,
    string? Genre, string Vortragsart, bool Repertoire, int? Schwierigkeitsgrad,
    int? DauerMinuten, string? Taktart, string? Tonart,
    List<MeineNotendateiDto> Dateien);

/// Eine Notendatei. Kein `StorageKey` und kein Hochlader - was ein Mitglied braucht, ist
/// der Name, die Groesse und der Weg zum Herunterladen.
public sealed record MeineNotendateiDto(int Id, string Dateiname, string MimeType, long Groesse);
