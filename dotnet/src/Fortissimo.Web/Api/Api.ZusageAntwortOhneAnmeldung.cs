using System.Net.Http.Json;
using System.Net;
using Fortissimo.Shared.ZusageAntwort;
using Fortissimo.Shared;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Api;

/// Zusage-Antwort (ohne Anmeldung) - Teil von `Api`, siehe ApiClient.cs.
public sealed partial class Api
{
    /// Zu- und Absage ueber den Link aus der Erinnerungsmail - **ohne Anmeldung**, das
    /// Geheimnis ist die UUID des Zusagesatzes (siehe ZusageAntwortController). Eine
    /// unbekannte UUID beantwortet der Server mit 404 "Dieser Link ist ungueltig".
    public Task<ZusageAnsichtDto> ZusageAnsicht(string uuid) =>
        Hole<ZusageAnsichtDto>($"zusage-antwort/{Uri.EscapeDataString(uuid)}");

    /// Setzt die Antwort. `AntworteDto` kennt bewusst kein OFFEN: Eine gegebene Antwort
    /// laesst sich aendern, nicht zuruecknehmen. Nach Fristende antwortet der Server mit
    /// 403 "Die Frist fuer eine Rueckmeldung ist abgelaufen" - die Frist entscheidet also
    /// der Server, nicht die Oberflaeche.
    public Task ZusageAntworten(string uuid, ZusageStatus status) =>
        Poste($"zusage-antwort/{Uri.EscapeDataString(uuid)}", new AntworteDto { Status = status });
}
