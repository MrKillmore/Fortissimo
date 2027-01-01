using System.Text.Json;
using System.Text.RegularExpressions;
using Fortissimo.Shared.Json;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Common;

public static partial class JsonEinstellungen
{
    // Die eigentlichen Regeln liegen in Fortissimo.Shared.Json.JsonVertrag, damit die
    // Blazor-Oberflaeche (die dieses API-Projekt nicht referenzieren darf) sie
    // mitbenutzen kann, ohne eine zweite Kopie zu pflegen.
    public static readonly JsonSerializerOptions Optionen = JsonVertrag.Optionen;

    public static JsonSerializerOptions Anwenden(JsonSerializerOptions o) => JsonVertrag.Anwenden(o);

    /// Validierungsfehler im Format des Frontends: `message` ist ein String-Array.
    public static IActionResult Validierungsantwort(ActionContext ctx)
    {
        var eintraege = ctx.ModelState.SelectMany(kv => kv.Value!.Errors.Select(e => (Feld: kv.Key, Fehler: e))).ToArray();

        // Eine ueberschrittene Upload-Grenze kommt nicht als Ausnahme bei der FehlerMiddleware
        // an, sondern als ModelState-Fehler des FromForm-Modelbindings. Ohne diesen Zweig
        // ergaebe sie einen englischen 400 statt des erwarteten 413. Was das Muster genau
        // treffen muss und warum, steht an AnfrageZuGrossMuster().
        if (eintraege.Any(e => AnfrageZuGrossMuster().IsMatch(RohText(e.Fehler) ?? "")))
            return new ObjectResult(new { statusCode = 413, message = "Die Anfrage überschreitet die zulässige Größe", error = "Payload Too Large" }) { StatusCode = 413 };

        var meldungen = eintraege.Select(e => Meldung(e.Feld, e.Fehler)).Where(m => m.Length > 0).Distinct().ToArray();
        if (meldungen.Length == 0) meldungen = ["Ungültige Anfrage"];
        return new ObjectResult(new { statusCode = 400, message = meldungen, error = "Bad Request" }) { StatusCode = 400 };
    }

    // "The JSON property 'x' could not be mapped to any .NET member contained in type '...'."
    [GeneratedRegex(@"^The JSON property '[^']+' could not be mapped")] private static partial Regex UnbekanntesFeldMuster();
    // "The JSON value could not be converted to System.Int32. Path: $.x | LineNumber: ..."
    [GeneratedRegex(@"^The JSON value could not be converted")] private static partial Regex TypfehlerMuster();
    // "The value 'EGAL' is not valid for Stufe." - der Enum-Modelbinder bei [FromQuery],
    // also ohne JSON.
    [GeneratedRegex(@"^The value '.*' is not valid for .+\.$")] private static partial Regex UngueltigerAufzaehlungswertMuster();
    // Der FormValueProvider faengt JEDEN Lesefehler des Multipart-Formulars ab und meldet ihn
    // mit demselben Praefix "Failed to read the request form. ...", auch wenn die Ursache gar
    // keine Groessenueberschreitung ist:
    //   - FormOptions.MultipartBodyLengthLimit: "... Multipart body length limit 100 exceeded."
    //   - Kestrels MaxRequestBodySize (BadHttpRequestException): "... Request body too large.
    //     The max request body size is N bytes."
    //   - kaputte Boundary: "... Form section has invalid Content-Disposition value: "
    //   - Teil ohne Content-Type-Boundary: "... Missing content-type boundary."
    //   - mitten im Upload abgebrochene Uebertragung: "... Unexpected end of Stream, ..."
    // Nur die ersten beiden sind tatsaechliche Groessenueberschreitungen - das Muster verlangt
    // deshalb zusaetzlich "exceeded" oder "too large" im Text, nicht nur den Praefix.
    [GeneratedRegex(@"^Failed to read the request form\..*(exceeded|too large)", RegexOptions.IgnoreCase)]
    private static partial Regex AnfrageZuGrossMuster();

    private static string? RohText(Microsoft.AspNetCore.Mvc.ModelBinding.ModelError e) =>
        !string.IsNullOrEmpty(e.ErrorMessage) ? e.ErrorMessage : e.Exception?.Message;

    /// Liefert nie den rohen Text einer JsonException an den Client - der ist englisch und
    /// traegt teils vollqualifizierte Typnamen.
    ///
    /// Gemustert wird IMMER der Text, gleich ob er aus `ErrorMessage` oder `Exception.Message`
    /// stammt: ASP.NET schreibt die rohe Ausnahme bei unbekanntem Feld und falschem Typ direkt
    /// in `ErrorMessage`, nicht in `Exception`. Der Feldname kommt aus dem ModelState-Schluessel
    /// - fuer JSON-Fehler ist das `JsonException.Path` ("$.zahl"), fuer DataAnnotations der
    /// Eigenschaftsname ("Pflicht"); "$." wird nur im ersten Fall abgeschnitten.
    private static string Meldung(string feld, Microsoft.AspNetCore.Mvc.ModelBinding.ModelError e)
    {
        var text = RohText(e);
        if (text is null) return "Ungültige Anfrage";

        var name = FeldName(feld);
        if (UnbekanntesFeldMuster().IsMatch(text)) return name.Length > 0 ? $"{name} darf nicht angegeben werden" : "Unbekanntes Feld darf nicht angegeben werden";
        if (TypfehlerMuster().IsMatch(text)) return name.Length > 0 ? $"{name} hat einen ungültigen Wert" : "Die Anfrage enthält einen ungültigen Wert";
        // Hier ist der ModelState-Schluessel der rohe .NET-Eigenschaftsname ("Stufe" statt
        // "stufe") - der Enum-Modelbinder bekommt nie einen JSON-Pfad zu sehen.
        if (UngueltigerAufzaehlungswertMuster().IsMatch(text)) return name.Length > 0 ? $"{ErsterKleinbuchstabe(name)} hat einen ungültigen Wert" : "Die Anfrage enthält einen ungültigen Wert";

        // Alles andere ist eine "echte" Meldung (DataAnnotations, [ApiController]-Validierung)
        // und wird unveraendert durchgereicht.
        return text;
    }

    private static string FeldName(string feld) => feld.StartsWith("$.") ? feld[2..] : feld;
    private static string ErsterKleinbuchstabe(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..];
}
