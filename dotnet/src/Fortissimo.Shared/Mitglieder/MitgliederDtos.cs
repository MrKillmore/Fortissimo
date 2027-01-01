using System.ComponentModel.DataAnnotations;
using Fortissimo.Shared.Json;

namespace Fortissimo.Shared.Mitglieder;

/// Wire-Form der Zuordnungstabelle `MitgliedAmt`. Bewusst eine eigene Lese-Form statt der
/// flachen `AmtIds`-Liste der Schreib-DTOs: Eine GET-Antwort darf nie unveraendert in ein
/// PATCH zurueckgeschickt werden koennen (siehe Merker
/// nested-response-roundtrip-validation-bug) - der abweichende Feldname und die abweichende
/// Form schliessen das strukturell aus. Gleiches Muster wie `VortragsartZeileDto`.
public sealed record AmtZeileDto(int MitgliedId, int AmtId);

/// Wire-Form der Zuordnungstabelle `MitgliedProbenreihe`, aus demselben Grund wie oben.
public sealed record ProbenreiheZeileDto(int MitgliedId, int ProbenreiheId);

/// Jede Spalte des Mitglieds, nicht nur die vom Formular gepflegten, dazu das berechnete
/// `Minderjaehrig`.
///
/// **`ProbenreiheId` und `IstAusbilder` gibt es seit dem 2026-09-15 nicht mehr**: Die
/// Probenreihe ist zur Liste `Probenreihen` geworden (ein Ausbilder ist auf der Anfaenger-
/// UND der Hauptprobe), das Ausbilder-Kennzeichen im Amt „Ausbilder" aufgegangen, das in
/// `Aemter` steht.
public sealed record MitgliedDto(
    int Id, string? Mitgliedsnummer, int? AnredeId, string Vorname, string Nachname, int? GeschlechtId,
    DateTime? Geburtsdatum, string? Strasse, string? Plz, string? Ort, string? Telefon, string? Email,
    int MitgliedsstatusId, DateTime? Eintrittsdatum, DateTime? Austrittsdatum, int? RegisterId,
    int? UserId, DateTime CreatedAt, bool NimmtAnSpielterminenTeil, bool BenachrichtigungPerEmail,
    long? AltId, int? JackengroesseId, int? HosengroesseId, bool Minderjaehrig,
    List<AmtZeileDto> Aemter, List<ProbenreiheZeileDto> Probenreihen);

public sealed class CreateMitgliedDto
{
    public string? Mitgliedsnummer { get; set; }

    public int? AnredeId { get; set; }

    private string _vorname = null!;

    [Required(ErrorMessage = "Vorname ist erforderlich")]
    [MinLength(1, ErrorMessage = "Vorname darf nicht leer sein")]
    public string Vorname { get => _vorname; set => _vorname = value?.Trim()!; }

    private string _nachname = null!;

    [Required(ErrorMessage = "Nachname ist erforderlich")]
    [MinLength(1, ErrorMessage = "Nachname darf nicht leer sein")]
    public string Nachname { get => _nachname; set => _nachname = value?.Trim()!; }

    public int? GeschlechtId { get; set; }

    public DateTime? Geburtsdatum { get; set; }

    public string? Strasse { get; set; }

    public string? Plz { get; set; }

    public string? Ort { get; set; }

    public string? Telefon { get; set; }

    [EmailAddress(ErrorMessage = "E-Mail-Adresse ist ungültig")]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Mitgliedsstatus ist erforderlich")]
    public int? MitgliedsstatusId { get; set; }

    public DateTime? Eintrittsdatum { get; set; }

    public DateTime? Austrittsdatum { get; set; }

    public int? RegisterId { get; set; }

    /// Die Aemter dieses Mitglieds (Stammdatenkategorie "aemter"). Weggelassen heisst
    /// "keins" - wie beim Instrumententyp ist die Liste die einzige Wahrheit, es gibt kein
    /// zusaetzliches Kennzeichen daneben.
    [ArrayEindeutig]
    public List<int>? AmtIds { get; set; }

    /// An welchen Probenreihen das Mitglied teilnimmt. Mehrere sind der Regelfall bei
    /// Ausbildern: Anfaengerprobe und Hauptprobe.
    [ArrayEindeutig]
    public List<int>? ProbenreihenIds { get; set; }

    public int? JackengroesseId { get; set; }

    public int? HosengroesseId { get; set; }

    public bool? NimmtAnSpielterminenTeil { get; set; }
}

/// PATCH-DTO auf `Feld&lt;T&gt;`-Basis. Vorname, Nachname, MitgliedsstatusId, AmtIds,
/// ProbenreihenIds und NimmtAnSpielterminenTeil duerfen fachlich nicht auf null gesetzt werden und tragen
/// deshalb `FeldMindestlaenge`/`FeldPflicht`; alle anderen echten Nullable-Spalten bleiben
/// ueber `Feld&lt;T&gt;` loeschbar.
public sealed class UpdateMitgliedDto
{
    public Feld<string> Mitgliedsnummer { get; set; }

    public Feld<int?> AnredeId { get; set; }

    private Feld<string> _vorname;

    [FeldMindestlaenge(1, ErrorMessage = "Vorname darf nicht leer sein")]
    public Feld<string> Vorname
    {
        get => _vorname;
        set => _vorname = value is { Gesetzt: true, Wert: not null } ? Feld<string>.Mit(value.Wert.Trim()) : value;
    }

    private Feld<string> _nachname;

    [FeldMindestlaenge(1, ErrorMessage = "Nachname darf nicht leer sein")]
    public Feld<string> Nachname
    {
        get => _nachname;
        set => _nachname = value is { Gesetzt: true, Wert: not null } ? Feld<string>.Mit(value.Wert.Trim()) : value;
    }

    public Feld<int?> GeschlechtId { get; set; }

    public Feld<DateTime?> Geburtsdatum { get; set; }

    public Feld<string> Strasse { get; set; }

    public Feld<string> Plz { get; set; }

    public Feld<string> Ort { get; set; }

    public Feld<string> Telefon { get; set; }

    [FeldEmailOderNull]
    public Feld<string> Email { get; set; }

    [FeldPflicht<int?>(ErrorMessage = "Mitgliedsstatus darf nicht auf null gesetzt werden")]
    public Feld<int?> MitgliedsstatusId { get; set; }

    public Feld<DateTime?> Eintrittsdatum { get; set; }

    public Feld<DateTime?> Austrittsdatum { get; set; }

    public Feld<int?> RegisterId { get; set; }

    /// Gesetzt heisst: Diese Liste ersetzt die bisherigen Aemter vollstaendig. Eine leere
    /// Liste nimmt also alle Aemter weg; weggelassen laesst sie unberuehrt.
    [FeldPflicht<List<int>>(ErrorMessage = "AmtIds darf nicht auf null gesetzt werden")]
    [FeldArrayEindeutig]
    public Feld<List<int>> AmtIds { get; set; }

    /// Ebenso: gesetzt ersetzt vollstaendig, weggelassen laesst unberuehrt.
    [FeldPflicht<List<int>>(ErrorMessage = "ProbenreihenIds darf nicht auf null gesetzt werden")]
    [FeldArrayEindeutig]
    public Feld<List<int>> ProbenreihenIds { get; set; }

    public Feld<int?> JackengroesseId { get; set; }

    public Feld<int?> HosengroesseId { get; set; }

    [FeldPflicht<bool?>(ErrorMessage = "NimmtAnSpielterminenTeil darf nicht auf null gesetzt werden")]
    public Feld<bool?> NimmtAnSpielterminenTeil { get; set; }
}
