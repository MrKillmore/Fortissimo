namespace Fortissimo.Shared.Termine;

/// <summary>
/// Beschreibt, ob ein Termin gelöscht werden darf und was dabei mit verschwindet.
/// </summary>
/// <param name="Loeschbar"><see langword="true"/>, wenn der Termin gelöscht werden darf; andernfalls <see langword="false"/>.</param>
/// <param name="Sperrgrund">Der Grund in einem Satz, warum nicht gelöscht werden darf, oder <see langword="null"/>, wenn <paramref name="Loeschbar"/> wahr ist.</param>
/// <param name="Zusagen">Die Zahl der Zusagen, die mit dem Termin gelöscht würden.</param>
/// <param name="Anwesenheiten">Die Zahl der Anwesenheiten, die mit dem Termin gelöscht würden.</param>
/// <param name="HatSpielauftrag">Ob ein Spielauftrag samt Datei mit dem Termin gelöscht würde.</param>
/// <param name="Dateien">Die Zahl der Dateien, die nur an diesem Termin hängen und mit ihm gelöscht würden.</param>
public sealed record TerminLoeschVorschauDto(
    bool Loeschbar,
    string? Sperrgrund,
    int Zusagen,
    int Anwesenheiten,
    bool HatSpielauftrag,
    int Dateien);
