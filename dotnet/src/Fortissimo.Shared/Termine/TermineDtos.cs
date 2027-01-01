using System.ComponentModel.DataAnnotations;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Terminarten;

// TerminStatus/SpielauftragStatus/RechnungStatus liegen in Fortissimo.Shared (Enums.cs) -
// eine geschachtelte Namespace-Deklaration sieht sie nicht automatisch.
using Fortissimo.Shared;

namespace Fortissimo.Shared.Termine;

/// Lese-Form einer Mindestbesetzungs-Zeile eines Termins - komplette Zeile inkl. eigener
/// Id und Fremdschluessel auf den Termin. Bewusst eine eigene Form statt
/// `MindestbesetzungSchreibDto`: Id/TerminId duerfen nie aus einer GET-Antwort in ein
/// PATCH zurueckwandern. Das Schreib-DTO selbst wird aus Fortissimo.Shared.Terminarten
/// wiederverwendet.
public sealed record MindestbesetzungZeileDto(int Id, int TerminId, int InstrumententypId, int Stimme, int Anzahl);

/// Die Basis-Lese-Form eines Termins - jede Spalte, nicht nur die vom Formular
/// gepflegten (Grid-Spaltenauswahl-Konvention).
public sealed record TerminDto(
    int Id, long? AltId, string Bezeichnung, DateTime Datum, int TerminartId, int? KundeId, int? PreisCent,
    TerminStatus Status, bool OeffentlichSichtbar, string? Auftrittsort, string? AuftrittsortUhrzeit,
    string? Treffpunkt, string? TreffpunktUhrzeit, int? DauerGesamtMinuten, int? DauerAuftrittMinuten,
    string? Ablaufplan, DateTime? ZusageAblaufdatum, DateTime? ErinnerungVorTerminGesendetAm, DateTime CreatedAt,
    List<MindestbesetzungZeileDto> Mindestbesetzung, string? KundeName = null);

public sealed record TerminSpielauftragDto(SpielauftragStatus Status);
public sealed record TerminRechnungDto(RechnungStatus Status);

/// Der Stand der Abrechnung als zuschaltbare Spalten der Terminliste
/// (`GET /termine` ohne `?jahr=`).
public sealed record TerminMitVorgaengenDto(
    int Id, long? AltId, string Bezeichnung, DateTime Datum, int TerminartId, int? KundeId, int? PreisCent,
    TerminStatus Status, bool OeffentlichSichtbar, string? Auftrittsort, string? AuftrittsortUhrzeit,
    string? Treffpunkt, string? TreffpunktUhrzeit, int? DauerGesamtMinuten, int? DauerAuftrittMinuten,
    string? Ablaufplan, DateTime? ZusageAblaufdatum, DateTime? ErinnerungVorTerminGesendetAm, DateTime CreatedAt,
    List<MindestbesetzungZeileDto> Mindestbesetzung, TerminSpielauftragDto? Spielauftrag, TerminRechnungDto? Rechnung, string? KundeName = null);

public sealed record ZusageZahlenDto(int Gesamt, int Zugesagt, int Offen);

/// Fuer die Monats-Agenda eines Jahres (`GET /termine?jahr=`).
public sealed record TerminMitZusagenDto(
    int Id, long? AltId, string Bezeichnung, DateTime Datum, int TerminartId, int? KundeId, int? PreisCent,
    TerminStatus Status, bool OeffentlichSichtbar, string? Auftrittsort, string? AuftrittsortUhrzeit,
    string? Treffpunkt, string? TreffpunktUhrzeit, int? DauerGesamtMinuten, int? DauerAuftrittMinuten,
    string? Ablaufplan, DateTime? ZusageAblaufdatum, DateTime? ErinnerungVorTerminGesendetAm, DateTime CreatedAt,
    List<MindestbesetzungZeileDto> Mindestbesetzung, ZusageZahlenDto ZusageZahlen, string? KundeName = null);

/// Eine Zeile der Besetzungsuebersicht eines Termins: Instrumententyp und Stimme, dazu die
/// drei Zahlen aus den Zusagen und - falls hinterlegt - die Mindestanzahl als Referenz.
///
/// Gezaehlt werden die Mitglieder, die fuer die Vortragsart DIESES Termins eine
/// Instrumentenzuordnung auf genau diesen Instrumententyp und diese Stimme haben UND zu
/// diesem Termin einen Zusage-Eintrag tragen. Wer keine Zuordnung fuer die Vortragsart hat,
/// erscheint in keiner Zeile.

public sealed record BesetzungZeileDto(
    int InstrumententypId, string Instrumententyp, int Stimme,
    int Zugesagt, int Abgesagt, int NichtBeantwortet,
    /// Wie viele der Gefragten tatsaechlich da waren (seit v4.0.3, Wunsch des Nutzers vom
    /// 2026-09-20). **Nicht** aus dem Zusagestand abgeleitet: Wer zugesagt hat und nicht
    /// kam, steht weiterhin unter `Zugesagt` - die Gegenueberstellung ist der Zweck.
    /// Vor dem Termin ist die Zahl 0, und das ist kein Sonderfall.
    int Anwesend,
    int? Mindestanzahl)
{
    /// Weniger Zusagen als die hinterlegte Mindestanzahl. Ohne Mindestanzahl gibt es nichts
    /// zu unterschreiten - dann `false`, nicht `true`.
    public bool Unterbesetzt => Mindestanzahl is { } mindest && Zugesagt < mindest;

    /// Wie viele fuer diese Besetzung ueberhaupt zur Verfuegung stehen - also alle, die zu
    /// DIESEM Termin gefragt wurden und dafuer zustaendig sind, gleichgueltig ob sie schon
    /// geantwortet haben.
    ///
    /// Ausdruecklich NICHT alle Vereinsmitglieder mit passender Instrumentenzuordnung: Zu
    /// einer Vorstandssitzung wird ein ganz anderer Kreis eingeladen als zu einem Auftritt.
    /// Eine Zahl aus dem Gesamtbestand haette mit diesem Termin nichts zu tun und waere
    /// schlicht falsch (Entscheidung des Nutzers am 2026-09-17).
    public int Moeglich => Zugesagt + Abgesagt + NichtBeantwortet;
}

/// Die Besetzungsuebersicht eines Termins. Haengt an der Terminart KEINE Vortragsart, sind
/// `VortragsartId` und `Vortragsart` null und `Zeilen` leer - es wird ausdruecklich nicht
/// ueber alle Vortragsarten summiert, weil ein Mitglied je Vortragsart eine eigene
/// Zuordnung hat und dabei mehrfach gezaehlt wuerde.
public sealed record TerminBesetzungDto(int? VortragsartId, string? Vortragsart, List<BesetzungZeileDto> Zeilen);

public sealed class CreateTerminDto
{
    private string _bezeichnung = null!;

    [Required(ErrorMessage = "Bezeichnung ist erforderlich")]
    [MinLength(1, ErrorMessage = "Bezeichnung darf nicht leer sein")]
    public string Bezeichnung { get => _bezeichnung; set => _bezeichnung = value?.Trim()!; }

    [Required(ErrorMessage = "Datum ist erforderlich")]
    public DateTime? Datum { get; set; }

    [Required(ErrorMessage = "Terminart ist erforderlich")]
    public int? TerminartId { get; set; }

    public int? KundeId { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Preis darf nicht negativ sein")]
    public int? PreisCent { get; set; }

    public bool? OeffentlichSichtbar { get; set; }

    public string? Auftrittsort { get; set; }
    public string? AuftrittsortUhrzeit { get; set; }
    public string? Treffpunkt { get; set; }
    public string? TreffpunktUhrzeit { get; set; }
    public int? DauerGesamtMinuten { get; set; }
    public int? DauerAuftrittMinuten { get; set; }
    public string? Ablaufplan { get; set; }
    public DateTime? ZusageAblaufdatum { get; set; }

    /// Fehlt sie, uebernimmt der Service die Mindestbesetzung der Terminart - eine
    /// leere Liste ist dagegen ausdruecklich "keine" und bleibt unangetastet (siehe
    /// TermineService.Create).
    public List<MindestbesetzungSchreibDto>? Mindestbesetzung { get; set; }
}

public sealed class UpdateTerminDto
{
    private Feld<string> _bezeichnung;

    [FeldMindestlaenge(1, ErrorMessage = "Bezeichnung darf nicht leer sein")]
    public Feld<string> Bezeichnung
    {
        get => _bezeichnung;
        set => _bezeichnung = value is { Gesetzt: true, Wert: not null } ? Feld<string>.Mit(value.Wert.Trim()) : value;
    }

    [FeldPflicht<DateTime?>(ErrorMessage = "Datum darf nicht auf null gesetzt werden")]
    public Feld<DateTime?> Datum { get; set; }

    [FeldPflicht<int?>(ErrorMessage = "Terminart darf nicht auf null gesetzt werden")]
    public Feld<int?> TerminartId { get; set; }

    public Feld<int?> KundeId { get; set; }

    [FeldBereich(0, ErrorMessage = "Preis darf nicht negativ sein")]
    public Feld<int?> PreisCent { get; set; }

    [FeldPflicht<TerminStatus?>(ErrorMessage = "Status darf nicht auf null gesetzt werden")]
    public Feld<TerminStatus?> Status { get; set; }

    [FeldPflicht<bool?>(ErrorMessage = "Öffentliche Sichtbarkeit darf nicht auf null gesetzt werden")]
    public Feld<bool?> OeffentlichSichtbar { get; set; }

    public Feld<string> Auftrittsort { get; set; }
    public Feld<string> AuftrittsortUhrzeit { get; set; }
    public Feld<string> Treffpunkt { get; set; }
    public Feld<string> TreffpunktUhrzeit { get; set; }
    public Feld<int?> DauerGesamtMinuten { get; set; }
    public Feld<int?> DauerAuftrittMinuten { get; set; }
    public Feld<string> Ablaufplan { get; set; }

    /// Nullbar (anders als die uebrigen Pflichtfelder oben): ein Termin ohne eigene
    /// Frist faellt auf das Termindatum selbst zurueck (siehe Antwortfrist.Stichtag) -
    /// das Loeschen ist hier eine fachlich sinnvolle Aktion, kein Unfall.
    public Feld<DateTime?> ZusageAblaufdatum { get; set; }

    [FeldPflicht<List<MindestbesetzungSchreibDto>>(ErrorMessage = "Mindestbesetzung darf nicht auf null gesetzt werden")]
    public Feld<List<MindestbesetzungSchreibDto>> Mindestbesetzung { get; set; }
}

public sealed class SetAnwesenheitDto
{
    [Required(ErrorMessage = "Mitglied-IDs sind erforderlich")]
    [ArrayEindeutig]
    public List<int> MitgliedIds { get; set; } = null!;
}

public sealed class SetEinzelAnwesenheitDto
{
    [Required(ErrorMessage = "Anwesend ist erforderlich")]
    public bool? Anwesend { get; set; }
}
