using Fortissimo.Web.Api;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Bausteine;

/// `IAsyncDisposable`, nicht ein Rueckruf beim Schliessen: MudBlazor verwirft die
/// Dialogkomponente, sobald der Dialog zugeht - egal ob ueber den Knopf, die Escape-Taste
/// oder einen Klick auf den Hintergrund. Ein eigener Rueckruf am Schliessen-Knopf haette
/// die beiden anderen Wege uebersehen.
///
/// Fallstrick: Wird waehrend des Ladens geschlossen, steigt `DisposeAsync` bei
/// `adresse is null` aus - die Blob-Adresse entsteht erst danach und bliebe bis zum
/// Neuladen der Seite im Speicher des Browsers. Dagegen steht `verworfen`, siehe
/// OnInitializedAsync.
public partial class VorschauDialog : IAsyncDisposable
{
    [CascadingParameter] private IMudDialogInstance Instanz { get; set; } = null!;

    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private Dateien Dateien { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    /// Die Datei liegt in der Ablage. Genau eines von beiden ist gesetzt - siehe
    /// <see cref="Inhalt"/>.
    [Parameter] public int? DateianhangId { get; set; }

    /// <summary>
    /// Ein bereits erzeugtes PDF, das nirgends abgelegt ist - der Listendruck und die
    /// Stammblätter kommen als Bytes zurück, ohne Dateianhang.
    ///
    /// Zwei Quellen in EINEM Dialog, statt einen zweiten daneben zu stellen: Der heikle
    /// Teil ist nicht das Laden, sondern die Blob-Verwaltung (Adresse anlegen, bei
    /// vorzeitigem Schließen wieder freigeben, `verworfen`-Merker). Ein zweiter Dialog
    /// wäre ein zweiter Ort, an dem das Freigeben vergessen werden kann - genau die
    /// Begründung, aus der schon PDF, Audio und Video hier zusammenliegen.
    /// </summary>
    [Parameter] public byte[]? Inhalt { get; set; }

    [Parameter, EditorRequired] public string Dateiname { get; set; } = null!;

    /// Der MIME-Typ aus dem Dateianhang. Er geht in den Blob und entscheidet, wie der
    /// Browser die Datei darstellt - ein PDF mit "application/octet-stream" wuerde im
    /// <iframe> als Download angeboten statt angezeigt.
    [Parameter, EditorRequired] public string MimeTyp { get; set; } = null!;

    [Parameter, EditorRequired] public Dateiart Art { get; set; }

    /// <summary>
    /// Wohin das gezeigte PDF abgelegt werden kann - etwa „Termin", 42, „Stadtfest".
    /// Bleibt es leer, gibt es den Knopf nicht: Aus einer Mitgliederliste heraus gibt es
    /// keinen einen Datensatz, an den die Liste gehörte.
    ///
    /// Angehängt wird **genau das PDF, das hier zu sehen ist** - nicht ein zweites, neu
    /// erzeugtes. Zwischen Ansehen und Anhängen könnte sich sonst etwas geändert haben,
    /// und abgelegt wäre dann nicht das, was jemand geprüft hat.
    /// </summary>
    [Parameter] public Druckziel? Ziel { get; set; }

    private bool haengtAn;
    private int? angehaengtAls;

    private string? adresse;
    private string? fehler;

    /// Gesetzt, sobald MudBlazor die Komponente verworfen hat: Der Abruf laeuft nach dem
    /// Schliessen weiter - der Fortsetzungsteil haengt am Dienst, nicht an der Komponente -,
    /// und ohne diesen Merker legte er eine Blob-Adresse an, die niemand mehr liest und
    /// niemand mehr freigibt.
    private bool verworfen;

    /// Der Inhalt wird EINMAL geholt, in OnInitializedAsync - nicht in
    /// OnParametersSetAsync: Ein Dialog bekommt seine Parameter beim Oeffnen und danach
    /// nicht mehr, und ein zweiter Abruf erzeugte eine zweite Blob-Adresse, von der die
    /// erste unfreigegeben zurueckbliebe.
    protected override async Task OnInitializedAsync()
    {
        try
        {
            var inhalt = Inhalt ?? await Api.DateianhangInhalt(DateianhangId!.Value);
            var neue = await Dateien.Objektadresse(inhalt, MimeTyp);
            // Zwischen dem Abruf und dieser Zeile kann der Benutzer laengst geschlossen
            // haben - bei einer grossen Datei ist das der wahrscheinlichste Fall. Dann
            // gibt der Ladepfad die Adresse selbst zurueck, denn `DisposeAsync` ist
            // vorbei und sah nur `adresse is null`.
            if (verworfen)
            {
                await Dateien.GibFrei(neue);
                return;
            }
            adresse = neue;
        }
        // Breit, nicht nur ApiFehler: Ein Verbindungsabbruch ist eine HttpRequestException,
        // und ein Fehler im JavaScript eine JSException - beide liefen sonst aus
        // OnInitializedAsync heraus, und es gibt kein ErrorBoundary im Projekt.
        catch (Exception)
        {
            fehler = "Die Datei konnte nicht geladen werden.";
        }
    }

    private void Schliessen() => Instanz.Close();

    /// Holt den Inhalt ein zweites Mal, statt die Blob-Adresse wiederzuverwenden:
    /// `Dateien.Herunterladen` (und darunter `Speichere`) ist der Weg, den das Projekt an
    /// vier anderen Stellen geht (Dateiliste, Dateibrowser, Rechnung, Spielauftrag), und er
    /// erzeugt seine eigene, kurzlebige Adresse. Ein zweiter Abruf fuer eine Datei, die der
    /// Benutzer ausdruecklich behalten will, ist billiger als eine zweite Machart.
    private Task Herunterladen() =>
        // Liegt der Inhalt schon vor, wird er direkt gespeichert - ein zweiter Abruf ginge
        // ins Leere, denn es gibt keinen Dateianhang dazu.
        Inhalt is { } bytes
            ? Dateien.Speichere(Dateiname, bytes, MimeTyp)
            : Dateien.Herunterladen(Api, Rueckmeldung, DateianhangId!.Value, Dateiname, MimeTyp);

    /// Die Kategorie, unter der ein gedrucktes Blatt abgelegt wird - dieselbe, die auch
    /// der Spielauftrag nimmt (`SpielauftraegeService.KategorieId`).
    private const string Ablagekategorie = "Dokument";

    /// <summary>
    /// Legt das gezeigte PDF am Zieldatensatz ab.
    ///
    /// Die Kategorie wird **hier** und **erst jetzt** aufgelöst: Sie ist ein Stammdatenwert
    /// und von der Verwaltung änderbar, es gibt sie also nicht garantiert. Und sie zu laden,
    /// bevor jemand den Knopf drückt, wäre eine Abfrage für nichts.
    /// </summary>
    private async Task Anhaengen()
    {
        if (Ziel is not { } ziel || Inhalt is not { } bytes) return;
        haengtAn = true;
        try
        {
            var kategorien = await Api.Stammdaten("dateikategorien");
            var kategorie = kategorien.FirstOrDefault(k => k.Wert == Ablagekategorie);
            if (kategorie is null)
            {
                // Nicht einfach die erste nehmen: Dann läge das Blatt unter „Klangbeispiel"
                // oder „Noten", und niemand fände es dort wieder.
                Rueckmeldung.Fehler($"Die Dateikategorie „{Ablagekategorie}\" fehlt - bitte in den Stammdaten anlegen.");
                return;
            }

            using var strom = new MemoryStream(bytes);
            var anhang = await Api.DateianhangHochladen(
                strom, Dateiname, "application/pdf", kategorie.Id, ziel.EntityType, ziel.EntityId);
            angehaengtAls = anhang.Id;
            Rueckmeldung.Erfolg($"Als Datei an {ziel.Bezeichnung} angehängt.");
        }
        catch (Exception e)
        {
            Rueckmeldung.Fehler(e is ApiFehler ? e.Message : "Die Datei konnte nicht angehängt werden.");
        }
        finally
        {
            haengtAn = false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        verworfen = true;
        if (adresse is null) return;
        // Ein Fehler beim Freigeben darf nichts umreissen: Wird der Dialog geschlossen,
        // weil die Verbindung zum Browser weg ist, wirft der JS-Aufruf - und ein werfendes
        // DisposeAsync risse den Renderer mit.
        try { await Dateien.GibFrei(adresse); }
        catch (Exception) { /* absichtlich still: der Browser raeumt spaetestens beim Neuladen auf */ }
    }
}
