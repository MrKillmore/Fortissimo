using System.Net.Http.Json;
using System.Net;
using Fortissimo.Shared.Push;
using Fortissimo.Shared.Version;
using Fortissimo.Shared;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Api;

/// Version und Push - Teil von `Api`, siehe ApiClient.cs.
public sealed partial class Api
{
    public Task<VersionsInfo> Version() => Hole<VersionsInfo>("version");

    /// Der Aenderungsverlauf - eigener Abruf, weil er eine Anmeldung verlangt.
    public Task<ChangelogAbschnitt[]> Changelog() => Hole<ChangelogAbschnitt[]>("version/changelog");

    /// Ob der angemeldete Benutzer auf "Was ist neu" hingewiesen werden soll.
    public Task<NeuigkeitenDto> Neuigkeiten() => Hole<NeuigkeitenDto>("version/neuigkeiten");

    /// Merkt sich am Server, dass der Benutzer "Was ist neu" fuer die laufende Version gesehen hat.
    public Task NeuigkeitenGesehen() => Poste("version/neuigkeiten/gesehen", new { });

    public Task<PushSchluesselAntwort> PushSchluessel() => Hole<PushSchluesselAntwort>("push/schluessel");

    public Task PushAbo(PushAboDto dto) => Poste("push/abo", dto);

    public Task PushAboKuendigen(string endpoint) =>
        Poste("push/abo/kuendigen", new PushKuendigungDto { Endpoint = endpoint });

    /// Das Ereignisprotokoll. Stufe und Bereich filtert der Server (sie bestimmen, welche
    /// 500 Eintraege kommen), und die Freitextsuche ebenfalls: Sie muss auch Details und
    /// Benutzer durchsuchen (ProtokollService.Liste), waehrend die Tabelle nur ueber
    /// sichtbare Spalten suchen wuerde.
    ///
    /// Der Endpunkt blaettert nicht: ProtokollService.Liste nimmt
    /// `Take(Math.Min(limit ?? 500, 500))` der neuesten Eintraege, ohne Cursor und ohne
    /// Gesamtzahl. Wer weiter zurueck will, grenzt ueber Stufe oder Bereich ein.
}
