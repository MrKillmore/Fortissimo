using System.Globalization;
using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Api;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace Fortissimo.Web.Bausteine;

public static class Dateigroesse
{
    /// Feste Kultur statt der Umgebungskultur, wie in `Common/Anzeige.cs`: Program.cs
    /// setzt zwar de-DE als Standard, aber ein Test laeuft ohne Program.cs - unter
    /// `LC_ALL=en_US.UTF-8` stand hier "2.0 kB" statt "2,0 kB".
    private static readonly CultureInfo De = new("de-DE");

    public static string Text(int bytes) =>
        bytes < 1024 ? $"{bytes} B"
        : bytes < 1024 * 1024 ? string.Format(De, "{0:N1} kB", bytes / 1024.0)
        : string.Format(De, "{0:N1} MB", bytes / (1024.0 * 1024.0));
}

public partial class Dateiliste
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private Dateien Dateien { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;
    [Inject] private MudBlazor.IDialogService DialogService { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    /// <summary>Gets or sets a value indicating whether files can only be viewed and downloaded.</summary>
    [Parameter] public bool NurLesen { get; set; }

    [Parameter] public string? EntityType { get; set; }
    [Parameter] public int? EntityId { get; set; }

    /// <summary>
    /// Blendet ueber der Liste ein Filterfeld nach Kategorie ein.
    ///
    /// **Seit v3.1.16 ohne Nutzer**: /dokumente war der einzige und hat ihn abgelegt - die
    /// Seite ist jetzt das Hochladen, gesucht wird im Dateibrowser (Nutzer am 2026-09-16).
    /// Der Parameter bleibt vorerst stehen, weil er gebaut, getestet und in einem Satz
    /// wieder angeschaltet ist; wer ihn beim naechsten Aufraeumen streicht, nimmt
    /// `DateilisteTests.Ohne_KategorieFilter_gibt_es_kein_Filterfeld` und den Zweig im
    /// Markup mit. Das ist kein Baustein auf Vorrat, sondern ein Rest - der Unterschied
    /// ist, dass er einmal einen Nutzer hatte.
    /// </summary>
    [Parameter] public bool KategorieFilter { get; set; }

    private List<DateianhangDto> dateien = [];
    private IReadOnlyList<Auswahleintrag> kategorien = [];
    private int? kategorieId;

    /// Die gewaehlten Dateien, in der Reihenfolge der Auswahl.
    private IReadOnlyList<IBrowserFile> auswahl = [];

    /// Die Nummer der Datei, die gerade hochgeladen wird (ab 1), fuer "Lade hoch: 3 von 12".
    private int fortschritt;

    /// Die Zahl der Dateien des laufenden Durchgangs, beim Start festgehalten.
    private int gesamt;

    /// Nur fuer `ResetAsync` nach dem Hochladen - siehe Hochladen().
    private MudBlazor.MudFileUpload<IReadOnlyList<IBrowserFile>>? dateifeld;

    /// Nur fuer `PruefzustandZuruecksetzen` nach dem Hochladen - siehe Hochladen().
    private Auswahlfeld? kategoriefeld;
    private bool laeuft = true;
    private bool laedtHoch;
    private string? fehler;

    /// Nach einem vollstaendig gelungenen Durchgang ist die Kategorie absichtlich leer und wird
    /// nicht rot gemeldet - bis wieder eine Datei gewaehlt ist.
    private bool meldungRuht;

    private bool KategorieFehlt => kategorieId is null && !meldungRuht;

    /// Siehe Hochladen(): dort vorgemerkt, in OnAfterRenderAsync ausgefuehrt.
    private bool pruefzustandFaellig;

    /// `null` heisst: alles anzeigen. Bewusst NICHT in `Laden()` an den Server gegeben,
    /// obwohl der Endpunkt `kategorieId` kennt: Nur beim Filtern im Browser bleiben die
    /// beiden Leertexte ("Keine Dateien in dieser Kategorie" gegen "Noch keine Dateien
    /// vorhanden") unterscheidbar.
    private int? filterId;

    private IReadOnlyList<DateianhangDto> Gefiltert =>
        filterId is { } k ? [.. dateien.Where(d => d.KategorieId == k)] : dateien;

    private void FilterGewaehlt(int? wert) => filterId = wert;

    private void Gewaehlt(IReadOnlyList<IBrowserFile>? gewaehlt)
    {
        auswahl = gewaehlt ?? [];
        if (auswahl.Count > 0) meldungRuht = false;
    }

    /// Der erste Durchgang NACH dem Hochladen - erst hier hat das Auswahlfeld den geleerten
    /// Wert uebernommen und seinen Pflichtfeldfehler gesetzt; jetzt loescht ihn das
    /// Zuruecksetzen wirklich. Das Flag faellt vorher, damit die Neuzeichnung aus
    /// `ResetValidationAsync` nicht gleich wieder hier hereinlaeuft.
    protected override async Task OnAfterRenderAsync(bool erstesMal)
    {
        if (!pruefzustandFaellig) return;
        pruefzustandFaellig = false;
        if (kategoriefeld is not null) await kategoriefeld.PruefzustandZuruecksetzen();
    }

    protected override Task OnParametersSetAsync() => Laden();

    /// Pflegt Name und Kategorie (Befund B-02). Die Kategorienliste ist hier ohnehin
    /// geladen - sie speist schon das Feld ueber der Liste.
    /// Fuehrt auf die Formularseite - seit dem 2026-09-15 gibt es keine Dialoge mehr fuer
    /// Formulare. `zurueck` traegt den aktuellen Pfad mit: Diese Liste steckt in einem
    /// Dutzend Seiten, und nach dem Speichern soll man wieder dort stehen.
    private void Bearbeiten(DateianhangDto d) =>
        Navigation.NavigateTo($"/dateien/{d.Id}/bearbeiten?zurueck={Uri.EscapeDataString(AktuellerPfad)}");

    /// Der Pfad, auf dem diese Liste gerade steht - samt Abfrageteil, damit ein gesetzter
    /// Reiter oder Filter den Rueckweg ueberlebt.
    private string AktuellerPfad => "/" + Navigation.ToBaseRelativePath(Navigation.Uri);

    private async Task Laden()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            dateien = await Api.Dateianhaenge(EntityType, EntityId, nurFreie: EntityType is null && EntityId is null);
            var werte = await Api.Stammdaten("dateikategorien");
            kategorien = Auswahleintrag.Aus(werte, kategorieId, w => w.Id, w => w.Aktiv, w => w.Wert, w => w.Sortierung);
        });
        laeuft = false;
    }

    /// Laedt die gewaehlten Dateien nacheinander hoch, alle in dieselbe Kategorie.
    ///
    /// Nacheinander, nicht gleichzeitig: Es laufen nie mehrere grosse Dateien zugleich, und eine
    /// abgelaufene Anmeldung wird nicht mehrfach erneuert. Eine gescheiterte Datei stoppt den
    /// Durchgang nicht - `Hochladebericht` sammelt, was nicht geklappt hat, und meldet es am Ende
    /// einmal. Die Liste laedt nur neu, wenn mindestens eine Datei angekommen ist.
    ///
    /// Aufraeumen nach dem Durchgang: Dateiwahl leeren, sobald etwas angekommen ist (die
    /// gescheiterten stehen in der Meldung, ein erneuter Versuch heisst, sie neu zu waehlen); die
    /// Kategorie auch, aber nur wenn ALLES geklappt hat - sonst bleibt sie stehen, damit man sie fuer
    /// diesen erneuten Versuch nicht noch einmal waehlen muss.
    private async Task Hochladen()
    {
        if (auswahl.Count == 0 || kategorieId is not { } kategorie) return;
        laedtHoch = true;

        // Alles, was sich waehrend des Durchgangs aendern koennte, wird hier festgehalten: die Dateien, ihre
        // Zahl und der Datensatz, an dem sie haengen (die Seite kann auf einen anderen Datensatz wechseln).
        var dateien = auswahl;
        gesamt = dateien.Count;
        var entityType = EntityType;
        var entityId = EntityId;
        var bericht = new Hochladebericht(gesamt);
        try
        {
            foreach (var datei in dateien)
            {
                fortschritt++;
                StateHasChanged();
                await Hochladen(datei, kategorie, entityType, entityId, bericht);
            }

            if (!bericht.NichtsGelungen)
            {
                auswahl = [];
                // Das Feld selbst zuruecksetzen, nicht nur `auswahl` leeren.
                if (dateifeld is not null) await dateifeld.ResetAsync();
            }

            if (bericht.AllesGelungen)
            {
                // Auch die Kategorie zurueck: Eine stillschweigend uebernommene Kategorie legt
                // die naechste Datei falsch ab, und das merkt niemand. Vor `Laden()`, damit die
                // Auswahlliste gleich ohne den "aktuell zugeordneten" inaktiven Wert neu entsteht.
                kategorieId = null;
                meldungRuht = true;
                Rueckmeldung.Erfolg(bericht.Text);
            }
            else
            {
                Rueckmeldung.Fehler(bericht.Text);
            }

            if (!bericht.NichtsGelungen) await Laden();

            // Nach dem Leeren auch den Pruefzustand der Kategorie zurueck: Sonst meldet das
            // Pflichtfeld sofort "Kategorie ist erforderlich" in Rot - unmittelbar neben der
            // gruenen Meldung.
            //
            // Nur vorgemerkt, nicht hier ausgefuehrt: Blazor rendert nach einem Ereignis erst,
            // wenn der Handler fertig ist - das Auswahlfeld erfaehrt den neuen (leeren) Wert
            // also nach dieser Zeile, und genau dieses Parameteruebernehmen setzt den Fehler.
            // Ein Zuruecksetzen an dieser Stelle liefe davor und waere wirkungslos. Siehe
            // OnAfterRenderAsync.
            if (bericht.AllesGelungen) pruefzustandFaellig = true;
        }
        finally
        {
            laedtHoch = false;
            fortschritt = 0;
        }
    }

    /// Laedt eine einzelne Datei hoch und vermerkt das Ergebnis im Bericht, ohne je zu werfen.
    private async Task Hochladen(IBrowserFile datei, int kategorie, string? entityType, int? entityId, Hochladebericht bericht)
    {
        try
        {
            // `long.MaxValue` heisst hier: KEIN Deckel in der Oberflaeche. Das Argument ist
            // trotzdem noetig - IBrowserFile.OpenReadStream hat die Vorgabe 512000 Bytes,
            // und ohne Argument scheiterte praktisch jede Datei bei 500 kB.
            //
            // Warum kein eigener Deckel: Die Oberflaeche kennt MAX_UPLOAD_MB nicht. Ein
            // zweiter Wert hier waere zwangslaeufig falsch - der Browser wiese Dateien ab,
            // die der Server annaehme. Die Grenze zieht DateianhaengeService: 413 mit
            // "Datei ist zu gross (maximal N MB)", und ApiFehler.Message reicht genau
            // diesen Satz durch.
            await using var strom = datei.OpenReadStream(long.MaxValue);
            await Api.DateianhangHochladen(strom, datei.Name, datei.ContentType, kategorie, entityType, entityId);
            bericht.Gelungen();
        }
        catch (ApiFehler e)
        {
            bericht.Gescheitert(datei.Name, e.Message);
        }
        catch (HttpRequestException)
        {
            bericht.Gescheitert(datei.Name, "Verbindung fehlgeschlagen");
        }
        catch (Exception)
        {
            bericht.Gescheitert(datei.Name, "unbekannter Fehler");
        }
    }

    private Task Loeschen(DateianhangDto d)
    {
        var parameter = new MudBlazor.DialogParameters<RueckfrageDialog>
        {
            { x => x.Frage, $"Soll „{d.Dateiname}“ wirklich gelöscht werden? Das kann nicht rückgängig gemacht werden." },
            { x => x.Tun, () => Api.DateianhangLoeschen(d.Id) },
            { x => x.ErfolgsMeldung, "Datei gelöscht." },
        };
        return DialogService.ZeigenUndNeuLaden($"„{d.Dateiname}“ löschen", parameter, Laden);
    }

    /// Was ein Klick auf den Dateinamen tut. Sonstige Dateien laedt der Browser herunter -
    /// fuer eine .docx gibt es keine eingebaute Anzeige, und ein leeres Fenster waere
    /// schlechter als der Download.
    private Task Oeffnen(DateianhangDto d, Dateiart art) =>
        art == Dateiart.Sonstige ? Herunterladen(d) : DialogService.ZeigeVorschau(d);

    private Task Herunterladen(DateianhangDto d) => Dateien.Herunterladen(Api, Rueckmeldung, d);

    /// Woran die Datei ausser dem eigenen Datensatz noch haengt. Der eigene bleibt draussen:
    /// Er ist die Seite, auf der man steht - ihn zu nennen waere Rauschen, ihn dort loesen zu
    /// koennen eine Falle (die Datei verschwaende aus der Liste, die man gerade ansieht).
    ///
    /// Im freien Ablagebereich (`EntityType` ist null) steht dagegen ALLES da: Dort ist
    /// gerade die Frage, wohin eine Datei gehoert.
    private IReadOnlyList<VerknuepfungZeileDto> Weitere(DateianhangDto d) =>
        [.. d.Verknuepfungen.Where(v => EntityType is null || v.EntityType != EntityType || v.EntityId != EntityId)];

    /// Der Anzeigename einer Verknuepfung. **Bewusst nur Art und Nummer**, nicht der Name des
    /// Datensatzes: Dafuer muesste diese Liste neun weitere Listen laden, an jeder der
    /// Nutzungsstellen, nur um eine Randnotiz zu beschriften. Wer es genau wissen will, hat
    /// den Dateibrowser - der loest auf, weil er die Listen ohnehin braucht.
    private static string Bezeichnung(VerknuepfungZeileDto v) => v.EntityType switch
    {
        "Mitglied" => $"Mitglied #{v.EntityId}",
        "Musikstueck" => $"Musikstück #{v.EntityId}",
        "Ausruestungsgegenstand" => $"Ausrüstung #{v.EntityId}",
        "Termin" => $"Termin #{v.EntityId}",
        "Kunde" => $"Kunde #{v.EntityId}",
        "Instrumententyp" => $"Instrument #{v.EntityId}",
        "Probenreihe" => $"Probenreihe #{v.EntityId}",
        "Einzelprobe" => $"Einzelprobe #{v.EntityId}",
        "Terminart" => $"Terminart #{v.EntityId}",
        "Vereinsdaten" => "Vereinsdaten",
        "Spielauftrag" => $"Spielauftrag #{v.EntityId}",
        "Rechnung" => $"Rechnung #{v.EntityId}",
        _ => $"{v.EntityType} #{v.EntityId}",
    };

    private void Verknuepfen(DateianhangDto d) =>
        Navigation.NavigateTo($"/dateien/{d.Id}/verknuepfen?zurueck={Uri.EscapeDataString(AktuellerPfad)}");

    /// Loest eine Verknuepfung. **Ohne Rueckfrage**, anders als das Loeschen der Datei: Hier
    /// gehen keine Bytes verloren, und der Weg zurueck ist derselbe Knopf, mit dem man sie
    /// gesetzt hat.
    private async Task Loesen(DateianhangDto d, VerknuepfungZeileDto v)
    {
        try
        {
            await Api.DateianhangVerknuepfungLoesen(d.Id, v.Id);
            Rueckmeldung.Erfolg("Verknüpfung gelöst.");
            await Laden();
        }
        catch (Fortissimo.Web.Api.ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
        }
    }
}
