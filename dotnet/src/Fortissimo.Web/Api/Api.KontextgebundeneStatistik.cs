using System.Net.Http.Json;
using System.Net;
using Fortissimo.Shared.Statistik;
using Fortissimo.Shared;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Api;

/// Kontextgebundene Statistik - Teil von `Api`, siehe ApiClient.cs.
public sealed partial class Api
{
    /// Die Auftrittsbilanz eines Kunden. Wie alle Statistik-Endpunkte ohne Parameter
    /// ausser der Id.
    public Task<KundeAuftrittsStatistikDto> KundeStatistik(int id) =>
        Hole<KundeAuftrittsStatistikDto>($"statistik/kunde/{id}");
}
