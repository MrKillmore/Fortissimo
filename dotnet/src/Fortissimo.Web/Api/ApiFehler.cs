using System.Net.Http.Json;
using System.Text.Json;

namespace Fortissimo.Web.Api;

/// Eine Antwort der API, die kein Erfolg war. Der Rumpf hat immer die Form
/// `{ statusCode, message, error }`; `message` ist eine Zeichenkette, bei
/// Validierungsfehlern ein Array davon.
public sealed class ApiFehler(int statusCode, string meldung) : Exception(meldung)
{
    public int StatusCode { get; } = statusCode;

    public static async Task<ApiFehler> Lies(HttpResponseMessage antwort)
    {
        var stand = (int)antwort.StatusCode;
        try
        {
            using var dokument = JsonDocument.Parse(await antwort.Content.ReadAsStringAsync());
            if (!dokument.RootElement.TryGetProperty("message", out var meldung)) return new ApiFehler(stand, Ersatz(stand));
            var text = meldung.ValueKind switch
            {
                JsonValueKind.String => meldung.GetString(),
                JsonValueKind.Array => string.Join(" ", meldung.EnumerateArray().Select(e => e.GetString())),
                _ => null,
            };
            return new ApiFehler(stand, OhneAuskunft(text) ? Ersatz(stand) : text!);
        }
        catch (JsonException)
        {
            // Ein Proxy oder ein Absturz kann etwas anderes als JSON liefern - dann bleibt
            // nur der Statuscode.
            return new ApiFehler(stand, Ersatz(stand));
        }
    }

    /// Die drei englischen Platzhalter, die das Backend selbst setzt, wenn es nichts zu
    /// sagen hat - `FehlerMiddleware` bei einer unbehandelten Ausnahme, `AuthEinrichtung`
    /// bei fehlendem Token und bei fehlender Rolle.
    ///
    /// **Nur genau diese Zeichenketten**, keine Pauschale nach Statuscode: Eine fachlich
    /// begruendete 403 ("Der letzte Administrator darf sich nicht selbst entziehen") ist
    /// dem Ersatztext ueberlegen und muss durchkommen.
    private static readonly string[] Platzhalter =
    [
        "Internal server error",
        "Unauthorized",
        "Forbidden resource",
    ];

    /// Die Antwort auf eine unbekannte Route lautet "Cannot GET /termine/9999". Geprueft
    /// wird der Praefix MIT dem Verb dahinter - ohne das Verb raeumte die Pruefung jede
    /// deutsche Meldung ab, die zufaellig mit "Cannot" beginnt.
    private static readonly string[] HttpVerben =
        ["GET", "POST", "PUT", "PATCH", "DELETE", "HEAD", "OPTIONS"];

    private static bool IstUnbekannteRoute(string meldung) =>
        HttpVerben.Any(verb => meldung.StartsWith($"Cannot {verb} ", StringComparison.Ordinal));

    /// "Keine Meldung" heisst nicht nur "kein `message`-Feld": Ein leeres Feld sagt nichts,
    /// und der englische Framework-Platzhalter ebenso wenig - sonst stuende auf einem
    /// durchweg deutschen Formular in Rot "Internal server error".
    ///
    /// FACHLICHE Servermeldungen bleiben unberuehrt.
    private static bool OhneAuskunft(string? meldung)
    {
        if (string.IsNullOrWhiteSpace(meldung)) return true;
        var text = meldung.Trim();
        return Platzhalter.Contains(text, StringComparer.OrdinalIgnoreCase) || IstUnbekannteRoute(text);
    }

    private static string Ersatz(int stand) => stand switch
    {
        401 => "Bitte melde dich erneut an.",
        403 => "Dafür fehlt dir die Berechtigung.",
        404 => "Das gibt es nicht (mehr).",
        >= 500 => "Der Server hat nicht geantwortet. Bitte versuche es später noch einmal.",
        _ => "Die Anfrage ist fehlgeschlagen.",
    };
}
