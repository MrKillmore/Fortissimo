using System.Net.Http.Json;
using System.Net;
using Fortissimo.Shared.Musikstuecke;
using Fortissimo.Shared;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Api;

/// Notenarchiv - Teil von `Api`, siehe ApiClient.cs.
public sealed partial class Api
{
    public Task<List<MusikstueckDto>> Musikstuecke() => Hole<List<MusikstueckDto>>("musikstuecke");

    public Task<MusikstueckDto> Musikstueck(int id) => Hole<MusikstueckDto>($"musikstuecke/{id}");

    public Task<MusikstueckDto> MusikstueckAnlegen(CreateMusikstueckDto dto) =>
        Poste<MusikstueckDto>("musikstuecke", dto);

    public Task<MusikstueckDto> MusikstueckAendern(int id, UpdateMusikstueckDto dto) =>
        Aendere<MusikstueckDto>($"musikstuecke/{id}", dto);
}
