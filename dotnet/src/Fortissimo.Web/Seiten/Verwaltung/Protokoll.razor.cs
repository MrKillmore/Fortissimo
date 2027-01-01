using System.Globalization;
using Fortissimo.Shared;
using Fortissimo.Shared.Protokoll;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Verwaltung;

/// Das Ereignisprotokoll - nur fuer Administratoren (die Seitenleiste zeigt den Punkt
/// sonst nicht, und die API antwortet mit 403; die Meldung des Servers landet dann im
/// Ladezustand). [Authorize] steht nicht an dieser Klasse, sondern in
/// Seiten/Verwaltung/_Imports.razor fuer den ganzen Ordner.
///
/// Stufe, Bereich und Freitextsuche filtert allesamt der Server (ProtokollFilterDto.Suche);
/// die Tabelle traegt deshalb OhneSuchfeld. Mehr als 500 Zeilen kommen nie.
public partial class Protokoll
{
    /// Mehr liefert der Endpunkt nicht (ProtokollService.ListeMax = 500).
    private const int Grenze = 500;

    /// Oeffentlich und statisch, weil die Beschriftungen zugleich die Sortier- und Suchwerte
    /// der Tabelle liefern - eine einzige Quelle.
    public static string StufeText(ProtokollStufe stufe) => stufe switch
    {
        ProtokollStufe.INFO => "Hinweis",
        ProtokollStufe.WARNUNG => "Warnung",
        ProtokollStufe.FEHLER => "Fehler",
        _ => stufe.ToString(),
    };

    public static string BereichText(ProtokollBereich bereich) => bereich switch
    {
        ProtokollBereich.ANMELDUNG => "Anmeldung",
        ProtokollBereich.BENUTZER => "Benutzer",
        ProtokollBereich.ERINNERUNGEN => "Erinnerungen",
        ProtokollBereich.NACHRICHTEN => "Nachrichten",
        ProtokollBereich.MAIL => "E-Mail",
        ProtokollBereich.PUSH => "Push",
        ProtokollBereich.SYSTEM => "System",
        _ => bereich.ToString(),
    };

    private static readonly (ProtokollStufe? Wert, string Text)[] Stufenwahl =
    [
        (null, "Alle Stufen"),
        (ProtokollStufe.INFO, "Hinweis"),
        (ProtokollStufe.WARNUNG, "Warnung"),
        (ProtokollStufe.FEHLER, "Fehler"),
    ];

    /// Die beiden Sichten auf `Stufenwahl`, die `Vorauswahl` braucht: die Werte in ihrer
    /// Reihenfolge und die Aufschrift dazu.
    private static readonly IReadOnlyList<ProtokollStufe?> Stufenwerte =
        [.. Stufenwahl.Select(s => s.Wert)];

    private static string StufenText(ProtokollStufe? wert) =>
        Stufenwahl.First(s => s.Wert == wert).Text;

    private static readonly ProtokollBereich[] Bereiche = Enum.GetValues<ProtokollBereich>();

    /// Alle sieben DTO-Felder ausser Id sind hier Spalte. Details steht auf
    /// StandardVerborgen: ein Stapelabzug sprengt jede Zeile, in voller Laenge steht er im
    /// Dialog.
    ///
    /// Der Sortwert der Zeitpunktspalte: nach der Anzeige "01.12.2026" sortiert stuende der
    /// Eintrag vor "31.01.2026".
    private static readonly List<Spalte<ProtokollEintragDto>> Spalten =
    [
        new("Zeitpunkt", e => Anzeige.ZeitpunktMitUhrzeit(e.Zeitpunkt),
            Sortwert: e => e.Zeitpunkt.ToString("s", CultureInfo.InvariantCulture)),
        new("Stufe", e => StufeText(e.Stufe)),
        new("Bereich", e => BereichText(e.Bereich)),
        new("Text", e => e.Text),
        new("Benutzer", e => e.Benutzer ?? "–"),
        new("Details", e => e.Details ?? "–", StandardVerborgen: true),
    ];

    // Voll qualifiziert: "Api" ist zugleich der Namensraum (Fortissimo.Web.Api) und die
    // Klasse darin - im Namensraum Fortissimo.Web.Seiten.Verwaltung (ebenfalls unter
    // Fortissimo.Web) gewinnt der umschliessende Namensraum vor dem using, der bare
    // Typname waere CS0118.
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    private List<ProtokollEintragDto> eintraege = [];
    private ProtokollStufe? stufe;
    private ProtokollBereich? bereich;
    private string? suche;
    private bool laeuft = true;
    private string? fehler;
    private bool bereinigt;

    protected override Task OnInitializedAsync() => Laden();

    /// Ueber Ladehelfer, nicht mit eigenem try/catch: Er faengt ApiFehler (Servermeldung)
    /// und breit Exception (Netzwerkfehler, Timeout, fehlgeschlagene Deserialisierung).
    private async Task Laden()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => eintraege = await Api.Protokoll(stufe, bereich, suche, Grenze));
        laeuft = false;
    }

    private Task SetzeStufe(ProtokollStufe? wert)
    {
        stufe = wert;
        return Laden();
    }

    private Task SetzeBereich(ProtokollBereich? wert)
    {
        bereich = wert;
        return Laden();
    }

    /// Sucht auf dem Server, nicht in der Tabelle (siehe Api.Protokoll): Der Suchtext muss
    /// auch Details und Benutzer treffen, und Details ist in der Tabelle vorgabeweise
    /// ausgeblendet.
    private Task SetzeSuche(string? wert)
    {
        suche = wert;
        return Laden();
    }

    /// Die Rueckfrage laeuft ueber MudBlazors eigenen Bestaetigungsdialog, nicht ueber
    /// FormularDialog: Der zeigt ein *Formular*, und hier gibt es kein Feld.
    ///
    /// Bewusst `catch (ApiFehler)` **und** `catch (Exception)`: Ein Netzwerkfehler ist
    /// kein ApiFehler und liefe an einem engeren Fang vorbei. Ladehelfer passt hier nicht -
    /// der liefert eine Meldung fuer den Ladezustand, dieser Vorgang meldet sich ueber die
    /// Snackbar.
    private async Task Bereinigen()
    {
        var bestaetigt = await DialogService.ShowMessageBoxAsync(
            "Protokoll bereinigen",
            "Hinweise, die älter als 90 Tage sind, sowie Warnungen und Fehler, die älter als ein Jahr sind, "
            + "werden entfernt. Das lässt sich nicht rückgängig machen.",
            yesText: "Bereinigen", cancelText: "Abbrechen");
        if (bestaetigt != true) return;

        bereinigt = true;
        try
        {
            var ergebnis = await Api.ProtokollBereinigen();
            Rueckmeldung.Erfolg(ergebnis.Geloescht == 0
                ? "Nichts zu bereinigen: kein Eintrag ist älter als seine Aufbewahrungsfrist."
                : $"{ergebnis.Geloescht} {(ergebnis.Geloescht == 1 ? "Eintrag" : "Einträge")} entfernt.");
            await Laden();
        }
        catch (ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
        }
        catch (Exception)
        {
            Rueckmeldung.Fehler("Die Bereinigung ist fehlgeschlagen.");
        }
        finally
        {
            bereinigt = false;
        }
    }

    /// Der Titel geht ueber ShowAsync(titel, parameter) und wird von MudDialog selbst
    /// gerendert - ProtokollDetail traegt deshalb kein eigenes TitleContent.
    private async Task Zeige(ProtokollEintragDto eintrag)
    {
        var parameter = new DialogParameters<ProtokollDetail> { { x => x.Eintrag, eintrag } };
        await DialogService.ShowAsync<ProtokollDetail>(
            $"{StufeText(eintrag.Stufe)} · {BereichText(eintrag.Bereich)}", parameter);
    }
}
