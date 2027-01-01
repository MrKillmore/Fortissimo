using Fortissimo.Shared;

namespace Fortissimo.Api.Termine;

/// <summary>
/// Die Regeln, nach denen ein vergangener Termin als „nicht abgeschlossen“ auffällt und nach denen er sich selbst abschließt.
/// </summary>
/// <remarks>
/// Eine einzige Stelle für beide Fragen: Ein Termin schließt sich genau dann selbst ab, wenn die Prüfliste an ihm nichts mehr zu beanstanden hätte.
/// </remarks>
public static class TerminPruefregeln
{
    /// <summary>
    /// Prüft einen Termin, der nicht storniert ist.
    /// </summary>
    /// <param name="status">Der Status des Termins.</param>
    /// <param name="preisCent">Der Preis in Cent (brutto), oder <see langword="null"/>.</param>
    /// <param name="hatAnwesenheit">Ob mindestens eine Anwesenheit gepflegt ist.</param>
    /// <param name="rechnung">Der Status der Rechnung, oder <see langword="null"/>, wenn es keine gibt.</param>
    /// <returns>Der Befund mit den Gründen.</returns>
    public static TerminBefund Pruefe(TerminStatus status, int? preisCent, bool hatAnwesenheit, RechnungStatus? rechnung) => new(
        StatusOffen: !status.IstDurchgefuehrt(),
        OhneAnwesenheit: status == TerminStatus.DURCHGEFUEHRT && !hatAnwesenheit,
        RechnungFehlt: preisCent > 0 && rechnung is null,
        RechnungOffen: rechnung == RechnungStatus.OFFEN);

    /// <summary>
    /// Bestimmt, ob ein durchgeführter Termin sich selbst abschließen soll.
    /// </summary>
    /// <param name="status">Der Status des Termins.</param>
    /// <param name="preisCent">Der Preis in Cent (brutto), oder <see langword="null"/>.</param>
    /// <param name="hatAnwesenheit">Ob mindestens eine Anwesenheit gepflegt ist.</param>
    /// <param name="rechnung">Der Status der Rechnung, oder <see langword="null"/>, wenn es keine gibt.</param>
    /// <returns><see langword="true"/>, wenn der Termin „durchgeführt“ ist und die Prüfung nichts mehr beanstandet; andernfalls <see langword="false"/>.</returns>
    public static bool SchliesstSichAb(TerminStatus status, int? preisCent, bool hatAnwesenheit, RechnungStatus? rechnung) =>
        status == TerminStatus.DURCHGEFUEHRT && !Pruefe(status, preisCent, hatAnwesenheit, rechnung).HatBefund;

    /// <summary>
    /// Bestimmt, warum ein Termin nicht gelöscht werden darf.
    /// </summary>
    /// <remarks>
    /// Zwei unabhängige Sperren: Eine Rechnung macht den Termin zum Vorgang, der gelaufen ist
    /// (die Rechnungsnummer muss bestehen bleiben), und ein abgeschlossener Termin ist
    /// erledigt. Wer einen abgeschlossenen Termin ohne Rechnung löschen will, setzt ihn erst
    /// auf einen anderen Status.
    /// </remarks>
    /// <param name="status">Der Status des Termins.</param>
    /// <param name="hatRechnung">Ob an dem Termin eine Rechnung hängt.</param>
    /// <param name="rechnungsnummer">Die Rechnungsnummer, soweit vorhanden; nur für die Meldung.</param>
    /// <returns>Der Grund in einem Satz, oder <see langword="null"/>, wenn gelöscht werden darf.</returns>
    public static string? LoeschSperrgrund(TerminStatus status, bool hatRechnung, string? rechnungsnummer)
    {
        if (hatRechnung)
            return rechnungsnummer is null
                ? "Zu diesem Termin gibt es eine Rechnung — er kann nicht gelöscht werden."
                : $"Zu diesem Termin gibt es die Rechnung {rechnungsnummer} — er kann nicht gelöscht werden.";
        if (status == TerminStatus.ABGESCHLOSSEN)
            return "Der Termin ist abgeschlossen — er kann nicht gelöscht werden. Setze zuerst einen anderen Status.";
        return null;
    }
}
