namespace Fortissimo.Shared.Termine;

/// <summary>
/// Ein vergangener Termin, der noch nicht abgeschlossen ist, samt den Gründen.
/// </summary>
/// <param name="Id">Die Id des Termins.</param>
/// <param name="Bezeichnung">Die Bezeichnung des Termins.</param>
/// <param name="Datum">Das Datum des Termins.</param>
/// <param name="Status">Der Status des Termins.</param>
/// <param name="StatusOffen"><see langword="true"/>, wenn der Termin vorbei ist, aber nicht auf „durchgeführt“ steht.</param>
/// <param name="OhneAnwesenheit"><see langword="true"/>, wenn der Termin durchgeführt ist, aber keine Anwesenheiten gepflegt sind.</param>
/// <param name="RechnungFehlt"><see langword="true"/>, wenn der Termin einen Preis hat, aber keine Rechnung.</param>
/// <param name="RechnungOffen"><see langword="true"/>, wenn es eine Rechnung gibt, die weder bezahlt noch storniert ist.</param>
public sealed record TerminPruefungDto(
    int Id, string Bezeichnung, DateTime Datum, TerminStatus Status,
    bool StatusOffen, bool OhneAnwesenheit, bool RechnungFehlt, bool RechnungOffen);
