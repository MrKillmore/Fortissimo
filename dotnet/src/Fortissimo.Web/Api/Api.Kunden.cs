using System.Net.Http.Json;
using System.Net;
using Fortissimo.Shared.Kunden;
using Fortissimo.Shared;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Api;

/// Kunden - Teil von `Api`, siehe ApiClient.cs.
public sealed partial class Api
{
    public Task<List<KundeDto>> Kunden() => Hole<List<KundeDto>>("kunden");

    public Task<KundeDto> Kunde(int id) => Hole<KundeDto>($"kunden/{id}");

    /// CreateKundeDto kennt kein Status - der Server setzt ERSTANFRAGE. Das ist kein
    /// Versehen des DTO, sondern die Fachregel: Ein Kunde wird zum Kunden, wenn der erste
    /// Auftrag steht, nicht beim Erfassen.
    public Task<KundeDto> KundeAnlegen(CreateKundeDto dto) => Poste<KundeDto>("kunden", dto);

    public Task<KundeDto> KundeAendern(int id, UpdateKundeDto dto) => Aendere<KundeDto>($"kunden/{id}", dto);

    /// <summary>Returns what is attached to a customer and whether it may be deleted.</summary>
    /// <param name="id">The customer.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the preview.</returns>
    public Task<KundeLoeschVorschauDto> KundeLoeschvorschau(int id) =>
        Hole<KundeLoeschVorschauDto>($"kunden/{id}/loeschvorschau");

    /// <summary>Deletes a customer.</summary>
    /// <param name="id">The customer.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public Task KundeLoeschen(int id) => Entferne($"kunden/{id}");
}
