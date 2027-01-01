using Fortissimo.Shared.Mitglieder;
using Fortissimo.Shared.Termine;

namespace Fortissimo.Web.Api;

/// <summary>
/// Auswertungen für die Verwaltung (Vereinsjubiläen, nicht abgeschlossene Termine) – Teil von <c>Api</c>, siehe ApiClient.cs.
/// </summary>
public sealed partial class Api
{
    /// <summary>Holt die Vereinsjubiläen aktiver Mitglieder für das laufende und das nächste Jahr.</summary>
    /// <returns>Eine Task mit den Jubiläen.</returns>
    public Task<List<JubilaeumDto>> Jubilaeen() => Hole<List<JubilaeumDto>>("mitglieder/jubilaeen");

    /// <summary>Holt die vergangenen Termine, die noch nicht abgeschlossen sind, samt den Gründen.</summary>
    /// <returns>Eine Task mit den auffälligen Terminen.</returns>
    public Task<List<TerminPruefungDto>> TerminPruefung() => Hole<List<TerminPruefungDto>>("termine/pruefung");

    /// <summary>Setzt die genannten Termine von Hand auf „abgeschlossen“.</summary>
    /// <param name="ids">Die Ids der Termine.</param>
    /// <returns>Eine Task, die abgeschlossen ist, wenn der Server geantwortet hat.</returns>
    public Task TermineAbschliessen(IEnumerable<int> ids) => Poste("termine/abschliessen", new TermineAbschliessenDto([.. ids]));
}
