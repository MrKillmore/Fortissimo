using Fortissimo.Shared.Mein;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Mein;

/// Das Notenarchiv, wie ein Mitglied es sieht - lesend.
public partial class Noten
{
    // Voll qualifiziert: "Api" ist zugleich der Namensraum und die Klasse darin.
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    [Inject] private Dateien Dateien { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    private List<MeinMusikstueckDto> noten = [];

    /// Welche Datei gerade geholt wird - der Knopf sperrt sich so lange gegen einen zweiten
    /// Klick. Eine Notendatei kann mehrere Megabyte haben.
    private int? laedt;
    private string suche = "";
    private bool laeuft = true;
    private string? fehler;

    protected override async Task OnInitializedAsync()
    {
        fehler = await Ladehelfer.Fehlermeldung(async () => noten = await Api.MeineNoten(),
            "Das Notenarchiv konnte nicht geladen werden.");
        laeuft = false;
    }

    /// Ob der Browser die Datei zeigen oder abspielen kann. Für alles andere (eine
    /// gepackte Sammlung etwa) gibt es kein Vorschau-Symbol - ein Knopf, der nur einen
    /// leeren Rahmen öffnet, ist schlimmer als keiner.
    private static bool Anzeigbar(MeineNotendateiDto datei) =>
        Dateiarten.Aus(datei.Dateiname, datei.MimeType) != Dateiart.Sonstige;

    /// Zeigt die Datei im Fenster - PDF, Aufnahme oder Bild.
    ///
    /// Der Inhalt wird HIER geholt und dem Dialog mitgegeben. Die Fassung, die der Dialog
    /// selbst nachlädt, geht über `/dateianhaenge/{id}/download` - und der gehört der
    /// Verwaltung.
    private async Task Ansehen(MeineNotendateiDto datei)
    {
        laedt = datei.Id;
        var fehlgeschlagen = await Ladehelfer.Fehlermeldung(async () =>
        {
            var inhalt = await Api.NotendateiInhalt(datei.Id);
            await DialogService.ZeigeInhaltVorschau(datei.Dateiname, inhalt, datei.MimeType);
        }, "Die Datei konnte nicht geladen werden.");
        laedt = null;

        if (fehlgeschlagen is not null) Rueckmeldung.Fehler(fehlgeschlagen);
    }

    private async Task Herunterladen(MeineNotendateiDto datei)
    {
        laedt = datei.Id;
        var fehlgeschlagen = await Ladehelfer.Fehlermeldung(async () =>
        {
            var inhalt = await Api.NotendateiInhalt(datei.Id);
            await Dateien.Speichere(datei.Dateiname, inhalt, datei.MimeType);
        }, "Die Datei konnte nicht geladen werden.");
        laedt = null;

        // Der Fehler geht in die Rückmeldung, nicht in den Ladezustand der Seite: Die Liste
        // steht ja weiterhin - nur dieser eine Abruf hat nicht geklappt.
        if (fehlgeschlagen is not null) Rueckmeldung.Fehler(fehlgeschlagen);
    }

    /// Gesucht wird über Titel, Komponist und Arrangeur - das sind die drei Angaben, nach
    /// denen jemand ein Stück sucht, das er im Kopf hat.
    private List<MeinMusikstueckDto> Gefundene =>
        suche.Length == 0
            ? noten
            : [.. noten.Where(m =>
                Enthaelt(m.Titel) || Enthaelt(m.Komponist) || Enthaelt(m.Arrangeur))];

    private bool Enthaelt(string? text) =>
        text is not null && text.Contains(suche, StringComparison.CurrentCultureIgnoreCase);

    /// Was unter dem Titel steht: Komponist, Vortragsart und Genre, soweit vorhanden.
    private static string Untertitel(MeinMusikstueckDto m) =>
        string.Join(" · ", new[] { m.Komponist, m.Vortragsart, m.Genre }
            .Where(t => !string.IsNullOrWhiteSpace(t)));

    /// Dateigrößen in der Einheit, die ein Mensch liest - Bytes sagen niemandem etwas
    /// darüber, ob eine Datei über das Mobilfunknetz zumutbar ist.
    private static string Groesse(long bytes) => bytes switch
    {
        >= 1024 * 1024 => $"{bytes / 1024.0 / 1024.0:0.#} MB",
        >= 1024 => $"{bytes / 1024.0:0} kB",
        _ => $"{bytes} B",
    };
}
