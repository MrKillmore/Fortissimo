using System.ComponentModel.DataAnnotations;
using Fortissimo.Shared.Json;

// KundeStatus liegt in Fortissimo.Shared (Enums.cs) - kein "using Fortissimo.Shared;" noetig,
// weil dieser Namespace (Fortissimo.Shared.Kunden) ihn ohnehin einschliesst.
namespace Fortissimo.Shared.Kunden;

public sealed record KundeDto(
    int Id, long? AltId, string Name, KundeStatus Status, string? Ansprechpartner, string? Strasse, string? Plz,
    string? Ort, string? Telefon, string? Email, string? StandardAuftrittsort, string? StandardAuftrittsortUhrzeit,
    string? StandardTreffpunkt, string? StandardTreffpunktUhrzeit, string? StandardAblaufplan,
    int? StandardDauerGesamtMinuten, int? StandardDauerAuftrittMinuten, DateTime CreatedAt);

public sealed class CreateKundeDto
{
    [Required(ErrorMessage = "Name ist erforderlich")]
    [MinLength(1, ErrorMessage = "Name darf nicht leer sein")]
    public string Name { get; set; } = null!;

    public string? Ansprechpartner { get; set; }
    public string? Strasse { get; set; }
    public string? Plz { get; set; }
    public string? Ort { get; set; }
    public string? Telefon { get; set; }

    [EmailAddress(ErrorMessage = "E-Mail-Adresse ist ungültig")]
    public string? Email { get; set; }

    public string? StandardAuftrittsort { get; set; }
    public string? StandardAuftrittsortUhrzeit { get; set; }
    public string? StandardTreffpunkt { get; set; }
    public string? StandardTreffpunktUhrzeit { get; set; }
    public string? StandardAblaufplan { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Dauer darf nicht negativ sein")]
    public int? StandardDauerGesamtMinuten { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Dauer darf nicht negativ sein")]
    public int? StandardDauerAuftrittMinuten { get; set; }
}

/// PATCH-DTO auf `Feld&lt;T&gt;`-Basis. Alle Adress-/Kontaktfelder sind in der Datenbank
/// echte Nullable-Spalten und bleiben ueber `Feld&lt;T&gt;` loeschbar (anders als bei
/// `UpdateUserDto.Email`: Kunde.Email ist fachlich optional, User.Email nicht). Nur Name
/// (Pflichttext) und Status (Enum ohne Nullwert) lassen sich nicht auf null setzen.
public sealed class UpdateKundeDto
{
    [FeldMindestlaenge(1, ErrorMessage = "Name darf nicht leer sein")]
    public Feld<string> Name { get; set; }

    [FeldPflicht<KundeStatus?>(ErrorMessage = "Status darf nicht auf null gesetzt werden")]
    public Feld<KundeStatus?> Status { get; set; }

    public Feld<string> Ansprechpartner { get; set; }
    public Feld<string> Strasse { get; set; }
    public Feld<string> Plz { get; set; }
    public Feld<string> Ort { get; set; }
    public Feld<string> Telefon { get; set; }

    [FeldEmailOderNull]
    public Feld<string> Email { get; set; }

    public Feld<string> StandardAuftrittsort { get; set; }
    public Feld<string> StandardAuftrittsortUhrzeit { get; set; }
    public Feld<string> StandardTreffpunkt { get; set; }
    public Feld<string> StandardTreffpunktUhrzeit { get; set; }
    public Feld<string> StandardAblaufplan { get; set; }

    [FeldBereich(0, ErrorMessage = "Dauer darf nicht negativ sein")]
    public Feld<int?> StandardDauerGesamtMinuten { get; set; }

    [FeldBereich(0, ErrorMessage = "Dauer darf nicht negativ sein")]
    public Feld<int?> StandardDauerAuftrittMinuten { get; set; }
}
