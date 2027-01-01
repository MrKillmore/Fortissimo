namespace Fortissimo.Api.Common;

/// Eine Antwort, kein Absturz: 4xx mit Nest-kompatiblem Rumpf { statusCode, message, error }.
public sealed class HttpFehler(int statusCode, object message) : Exception(message is string s ? s : string.Join("; ", (string[])message))
{
    public int StatusCode { get; } = statusCode;
    public object Nachricht { get; } = message;
    public string Error => StatusCode switch
    {
        400 => "Bad Request", 401 => "Unauthorized", 403 => "Forbidden", 404 => "Not Found",
        409 => "Conflict", 413 => "Payload Too Large", 429 => "Too Many Requests", _ => "Internal Server Error",
    };

    // Es gibt bewusst keine Ungueltig(string[])-Fabrik: nichts im aktuellen Umfang ruft
    // sie auf. Der Konstruktor akzeptiert weiterhin ein string[] direkt
    // (new HttpFehler(400, meldungen)), falls ein spaeteres Modul mehrere
    // Validierungsmeldungen auf einmal braucht - "message ist string oder string[]" bleibt
    // damit ohne toten Code in der oeffentlichen Flaeche gueltig.
    public static HttpFehler Ungueltig(string m) => new(400, m);
    public static HttpFehler NichtAngemeldet(string? m = null) => new(401, m ?? "Unauthorized");
    public static HttpFehler Verboten(string? m = null) => new(403, m ?? "Forbidden resource");
    public static HttpFehler NichtGefunden(string m) => new(404, m);
    public static HttpFehler Konflikt(string m) => new(409, m);
    public static HttpFehler ZuGross(string m) => new(413, m);
}
