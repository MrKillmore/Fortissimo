using System.Net.Http.Json;
using System.Net;
using Fortissimo.Shared.Statistik;
using Fortissimo.Shared;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Api;

/// Statistik: die sechs Uebersichten - Teil von `Api`, siehe ApiClient.cs.
public sealed partial class Api
{
    /// **Alle acht Statistik-Endpunkte sind parameterlos** (sechs Uebersichten plus zwei
    /// mit Id) - eine fachliche Festlegung, keine Luecke.
    /// <summary>Loads the key figures per calendar year, newest first.</summary>
    /// <returns>A task that represents the asynchronous operation. The task result contains one entry per year.</returns>
    public Task<List<JahresUeberblickDto>> StatistikJahre() => Hole<List<JahresUeberblickDto>>("statistik/jahre");

    /// <summary>Loads the invitations behind a member's quota.</summary>
    /// <param name="mitgliedId">The member.</param>
    /// <param name="art">Which invitations are listed.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the invitations.</returns>
    public Task<ZusagenDetailDto> StatistikZusagenDetail(int mitgliedId, ZusagenDetailArt art) =>
        Hole<ZusagenDetailDto>($"statistik/zuverlaessigkeit/{mitgliedId}?art={art}");

    public Task<MitgliederStatistikDto> StatistikMitglieder() =>
        Hole<MitgliederStatistikDto>("statistik/mitglieder");

    public Task<TerminStatistikDto> StatistikTermine() => Hole<TerminStatistikDto>("statistik/termine");

    public Task<ZuverlaessigkeitStatistikDto> StatistikZuverlaessigkeit() =>
        Hole<ZuverlaessigkeitStatistikDto>("statistik/zuverlaessigkeit");

    public Task<ProbenplanungStatistikDto> StatistikProbenplanung() =>
        Hole<ProbenplanungStatistikDto>("statistik/probenplanung");

    public Task<AusruestungsStatistikDto> StatistikAusruestung() =>
        Hole<AusruestungsStatistikDto>("statistik/ausruestung");

    public Task<NotenarchivStatistikDto> StatistikNotenarchiv() =>
        Hole<NotenarchivStatistikDto>("statistik/notenarchiv");
}
