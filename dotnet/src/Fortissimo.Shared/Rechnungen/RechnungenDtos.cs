using Fortissimo.Shared;
using Fortissimo.Shared.Json;

namespace Fortissimo.Shared.Rechnungen;

/// Eckdaten des Termins, wie `findAll` sie ueber `include: { termin: { select: { id,
/// bezeichnung } } }` anreichert.
public sealed record RechnungTerminInfoDto(int Id, string Bezeichnung);

/// Die rohe Zeile, wie `create`/`update` sie zurueckgeben - ohne den Termin, den diese
/// beiden Aufrufe nie mitladen (anders als `findAll`, siehe <see cref="RechnungMitTerminDto"/>).
public sealed record RechnungDto(
    int Id, int TerminId, string? Rechnungsnummer, int BruttoCent, int SteuersatzProzent, int SteuerbetragCent,
    Zahlungsart? Zahlungsart, RechnungStatus Status, DateTime CreatedAt,
    DateTime? VersendetAm, string? VersendetAn, int? DateianhangId);

public sealed record RechnungMitTerminDto(
    int Id, int TerminId, string? Rechnungsnummer, int BruttoCent, int SteuersatzProzent, int SteuerbetragCent,
    Zahlungsart? Zahlungsart, RechnungStatus Status, DateTime CreatedAt,
    DateTime? VersendetAm, string? VersendetAn, int? DateianhangId, RechnungTerminInfoDto Termin);

/// <summary>
/// BruttoCent und SteuersatzProzent sind in Prisma NOT NULL (siehe Rechnung.bruttoCent /
/// .steuersatzProzent) - ein PATCH darf sie also weglassen (Feld bleibt unangetastet), aber
/// nicht auf null setzen (siehe FeldPflicht&lt;T&gt; und Kunde.Status als Vorbild). Zahlungsart
/// ist dagegen eine echte Nullable-Spalte und darf ausdruecklich geloescht werden.
/// </summary>
public sealed class UpdateRechnungDto
{
    /// Der Endbetrag inklusive Umsatzsteuer.
    [FeldPflicht<int?>(ErrorMessage = "Betrag darf nicht auf null gesetzt werden")]
    [FeldBereich(0, ErrorMessage = "Betrag darf nicht negativ sein")]
    public Feld<int?> BruttoCent { get; set; }

    [FeldPflicht<int?>(ErrorMessage = "Steuersatz darf nicht auf null gesetzt werden")]
    [FeldBereich(0, ErrorMessage = "Steuersatz darf nicht negativ sein")]
    public Feld<int?> SteuersatzProzent { get; set; }

    public Feld<Zahlungsart?> Zahlungsart { get; set; }

    [FeldPflicht<RechnungStatus?>(ErrorMessage = "Status darf nicht auf null gesetzt werden")]
    public Feld<RechnungStatus?> Status { get; set; }
}
