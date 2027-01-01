using Fortissimo.Shared;
using Fortissimo.Shared.ZusageAntwort;
using Fortissimo.Web.Api;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Oeffentlich;

/// Zu- und Absage ueber den Link aus der Erinnerungsmail - **ohne Anmeldung**. Das
/// Geheimnis ist die UUID des Zusagesatzes; sie oeffnet genau diesen einen Termin.
///
/// Die Seite setzt die Antwort **nicht** beim Aufruf, sondern erst auf einen Klick:
/// E-Mail-Programme und Sicherheitsscanner rufen Links im Hintergrund ab, um Vorschauen zu
/// bauen oder Schadsoftware zu pruefen. Ein Link, der die Zusage direkt setzt, waere
/// beantwortet, bevor ihn ein Mensch gesehen hat.
///
/// Darueber hinaus KEINE eigene Absicherung: keine Einmal-Verriegelung, keine Ablauflogik
/// in der Oberflaeche. Eine unbekannte UUID beantwortet der Server mit 404, eine
/// abgelaufene Frist mit 403 - beides mit seiner eigenen Meldung, die hier unveraendert
/// erscheint.
public partial class Zusage
{
    // Voll qualifiziert: siehe Anmelden.razor.cs (CS0118).
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    [Parameter] public string Uuid { get; set; } = "";

    private ZusageAnsichtDto? ansicht;
    private bool laeuft = true;
    private string? fehler;

    /// Ein Fehler BEIM ANTWORTEN - eigener Traeger neben `fehler`, weil `<Ladezustand>`
    /// seinen Fehlerzweig STATT des Inhalts rendert.
    private string? sendefehler;

    private bool sendet;
    private bool gespeichert;

    /// Der zuletzt geladene Link - derselbe Waechter wie in `NachrichtDetail`:
    /// `OnParametersSetAsync` laeuft bei jeder Parameterzuweisung, und ein Laden je
    /// Rendervorgang waere ein Kreis.
    private string? zuletztGeladen;

    protected override async Task OnParametersSetAsync()
    {
        if (zuletztGeladen == Uuid) return;
        zuletztGeladen = Uuid;
        laeuft = true;
        await Laden();
        laeuft = false;
    }

    /// Die Servermeldung kommt auf den Schirm - bei einer unbekannten UUID also "Dieser
    /// Link ist ungültig" (ZusageAntwortService.Lade). Die feste Meldung hier unten ist der
    /// Ersatz fuer alles, was keine Servermeldung mitbringt - Netzwerkfehler etwa.
    private async Task Laden()
    {
        var meldung = await Ladehelfer.Fehlermeldung(
            async () => ansicht = await Api.ZusageAnsicht(Uuid),
            "Dieser Link ist ungültig oder gehört zu einem gelöschten Termin.");
        fehler = ansicht is null ? meldung : null;
        sendefehler = ansicht is null ? null : meldung;
    }

    private async Task Antworten(ZusageStatus status)
    {
        sendet = true;
        sendefehler = null;
        try
        {
            await Api.ZusageAntworten(Uuid, status);
            gespeichert = true;
            // Neu laden statt den Stand hier zu setzen: Der Server kennt auch die Frist,
            // und ein zweiter Versuch nach Fristende soll den Knopf verschwinden lassen.
            await Laden();
        }
        catch (ApiFehler e)
        {
            sendefehler = e.Message;
        }
        catch (Exception)
        {
            sendefehler = "Die Antwort konnte nicht gespeichert werden.";
        }
        finally
        {
            sendet = false;
        }
    }

    /// "Marktplatz, 14:00 Uhr" - die Uhrzeit ist optional, der Ort nicht.
    private static string MitUhrzeit(string? ort, string? uhrzeit) =>
        string.IsNullOrWhiteSpace(uhrzeit) ? ort ?? "" : $"{ort}, {uhrzeit} Uhr";
}
