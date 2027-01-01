namespace Fortissimo.Api.Termine;

/// <summary>
/// Das Ergebnis der Prüfung eines vergangenen Termins: welche Gründe dagegen sprechen, ihn als abgeschlossen zu betrachten.
/// </summary>
/// <param name="StatusOffen">Der Termin steht weder auf „durchgeführt“ noch auf „abgeschlossen“.</param>
/// <param name="OhneAnwesenheit">Der Termin ist durchgeführt, aber es sind keine Anwesenheiten gepflegt.</param>
/// <param name="RechnungFehlt">Der Termin hat einen Preis, aber keine Rechnung.</param>
/// <param name="RechnungOffen">Es gibt eine Rechnung, die weder bezahlt noch storniert ist.</param>
public readonly record struct TerminBefund(bool StatusOffen, bool OhneAnwesenheit, bool RechnungFehlt, bool RechnungOffen)
{
    /// <summary>Gets a value indicating whether mindestens ein Grund vorliegt.</summary>
    public bool HatBefund => StatusOffen || OhneAnwesenheit || RechnungFehlt || RechnungOffen;
}
