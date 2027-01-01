using System.Net;
using Fortissimo.Web.Api;

namespace Fortissimo.Web.Tests.Api;

/// Die eine Stelle, an der aus einer Fehlerantwort der Satz wird, den der Benutzer liest.
/// Bis zur Modulpruefung von Teilplan 4d (Punkt 3 der bekannten Punkte) hatte sie keine
/// eigene Testklasse - gemessen wurde sie nur mittelbar ueber die Seiten, und genau der
/// englische Durchschlag unten blieb dabei unbemerkt.
public class ApiFehlerTests
{
    private static ApiFehler Lies(HttpStatusCode stand, string rumpf) =>
        ApiFehler.Lies(new HttpResponseMessage(stand) { Content = new StringContent(rumpf) })
            .GetAwaiter().GetResult();

    /// Der Regelfall und der Grund fuer die ganze Machart: Eine FACHLICHE Servermeldung ist
    /// der festen Ersatzmeldung der Vorlage klar ueberlegen und kommt unveraendert an.
    [Test]
    public void Eine_fachliche_Servermeldung_kommt_unveraendert_an()
    {
        var fehler = Lies(HttpStatusCode.NotFound,
            """{"statusCode":404,"message":"Terminart 8 existiert nicht","error":"Not Found"}""");

        Assert.That(fehler.Message, Is.EqualTo("Terminart 8 existiert nicht"));
        Assert.That(fehler.StatusCode, Is.EqualTo(404));
    }

    /// **Der Befund.** `FehlerMiddleware` schreibt bei einer unbehandelten Ausnahme genau
    /// diesen englischen Platzhalter (FehlerMiddleware.cs:32) - er ist keine Auskunft,
    /// sondern das Eingestaendnis, dass es keine gibt. Vorher stand er unveraendert in Rot
    /// auf einem durchweg deutschen Formular; jetzt gilt er wie ein fehlendes `message`.
    /// SABOTAGE: In `ApiFehler.OhneAuskunft` den Vergleich auf `FrameworkPlatzhalter`
    /// streichen -> dieser Test wird rot.
    [Test]
    public void Der_englische_Platzhalter_des_Frameworks_wird_zum_deutschen_Ersatztext()
    {
        var fehler = Lies(HttpStatusCode.InternalServerError,
            """{"statusCode":500,"message":"Internal server error","error":"Internal Server Error"}""");

        Assert.That(fehler.Message,
            Is.EqualTo("Der Server hat nicht geantwortet. Bitte versuche es später noch einmal."));
    }

    /// Auch ein leeres `message` ist keine Meldung - sonst stuende auf dem Formular ein
    /// leerer roter Kasten.
    [Test]
    public void Ein_leeres_message_Feld_gilt_wie_keine_Meldung()
    {
        var fehler = Lies(HttpStatusCode.BadRequest, """{"statusCode":400,"message":"  ","error":"Bad Request"}""");

        Assert.That(fehler.Message, Is.EqualTo("Die Anfrage ist fehlgeschlagen."));
    }

    /// Validierungsfehler kommen als Array von Zeichenketten (JsonEinstellungen.
    /// Validierungsantwort) - und die sind deutsch, sie gehoeren zusammengefuegt angezeigt.
    [Test]
    public void Mehrere_Validierungsmeldungen_werden_zusammengefuegt()
    {
        var fehler = Lies(HttpStatusCode.BadRequest,
            """{"statusCode":400,"message":["Bezeichnung ist erforderlich","Datum ist erforderlich"],"error":"Bad Request"}""");

        Assert.That(fehler.Message, Is.EqualTo("Bezeichnung ist erforderlich Datum ist erforderlich"));
    }

    [Test]
    public void Ohne_message_Feld_bleibt_der_Ersatztext_zum_Statuscode()
    {
        var fehler = Lies(HttpStatusCode.Forbidden, """{"statusCode":403,"error":"Forbidden"}""");

        Assert.That(fehler.Message, Is.EqualTo("Dafür fehlt dir die Berechtigung."));
    }

    /// Ein Proxy oder ein Absturz kann HTML statt JSON liefern - dann bleibt nur der
    /// Statuscode, und der Satz ist trotzdem deutsch.
    [Test]
    public void Ein_Rumpf_der_kein_JSON_ist_faellt_auf_den_Statuscode_zurueck()
    {
        var fehler = Lies(HttpStatusCode.RequestEntityTooLarge, "<html><body>413 Request Entity Too Large</body></html>");

        Assert.That(fehler.Message, Is.EqualTo("Die Anfrage ist fehlgeschlagen."));
    }

    /// **Befund L2 der Handpruefung von Teilplan 4d.** Drei weitere englische Platzhalter
    /// derselben Machart erreichten den Benutzer unveraendert: `AuthEinrichtung.cs:18`
    /// schickt ohne Token `"Unauthorized"`, Zeile 19 bei fehlender Rolle
    /// `"Forbidden resource"`, und `Program.cs:176` beantwortet eine unbekannte Route mit
    /// `"Cannot GET /pfad"`. Alle drei sind keine Auskunft, sondern der Nachbau der
    /// Nest-Antworten der Vorlage - gemessen an der laufenden API, nicht abgeschrieben.
    /// SABOTAGE: In `ApiFehler.OhneAuskunft` den jeweiligen Vergleich streichen -> die
    /// betroffene Zeile wird rot.
    [TestCase(401, "Unauthorized", "Bitte melde dich erneut an.")]
    [TestCase(403, "Forbidden resource", "Dafür fehlt dir die Berechtigung.")]
    [TestCase(404, "Cannot GET /termine/9999", "Das gibt es nicht (mehr).")]
    [TestCase(404, "Cannot PATCH /termine/9999", "Das gibt es nicht (mehr).")]
    public void Die_englischen_Platzhalter_der_API_werden_zum_deutschen_Ersatztext(
        int stand, string message, string erwartet)
    {
        var fehler = Lies((HttpStatusCode)stand, $$"""{"statusCode":{{stand}},"message":"{{message}}"}""");

        Assert.That(fehler.Message, Is.EqualTo(erwartet));
    }

    /// Der Gegentest, ohne den der obige zu viel abraeumte: Eine FACHLICHE 403-Meldung des
    /// Backends kommt weiter durch. Der Satz hier ist nicht erfunden - er steht wortgleich
    /// in `Mein/MeinService.cs:141` und ist dem festen Ersatztext deutlich ueberlegen: Er
    /// sagt dem Mitglied, WARUM es seine Zusage nicht mehr aendern kann und an wen es sich
    /// jetzt wenden muss. Genau deshalb raeumt `OhneAuskunft` nur die drei belegten
    /// Platzhalter ab und nicht pauschal jede 403.
    [Test]
    public void Eine_fachliche_403_Meldung_bleibt_stehen()
    {
        var fehler = Lies(HttpStatusCode.Forbidden,
            """{"statusCode":403,"message":"Die Antwortfrist ist abgelaufen. Änderungen nimmt jetzt nur noch die Verwaltung vor.","error":"Forbidden"}""");

        Assert.That(fehler.Message,
            Is.EqualTo("Die Antwortfrist ist abgelaufen. Änderungen nimmt jetzt nur noch die Verwaltung vor."));
    }

    /// Und die Gegenprobe zur Vorsilbe: "Cannot" ist nur als Nest-Platzhalter gemeint,
    /// nicht als Anfang jedes englischen Satzes - eine fachliche Meldung, die zufaellig so
    /// beginnt, traegt kein HTTP-Verb dahinter und bleibt deshalb stehen.
    [Test]
    public void Ein_Satz_der_nur_mit_Cannot_beginnt_bleibt_stehen()
    {
        var fehler = Lies(HttpStatusCode.NotFound,
            """{"statusCode":404,"message":"Cannot find member 42"}""");

        Assert.That(fehler.Message, Is.EqualTo("Cannot find member 42"));
    }
}
