using Fortissimo.Shared;
using Fortissimo.Shared.Nachrichten;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class Nachrichten
{
    // Voll qualifiziert: "Api" ist zugleich Namensraum und Klasse, der umschliessende
    // Namensraum gewinnt sonst vor dem using (CS0118).
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    private List<NachrichtDto> nachrichten = [];
    private bool laeuft = true;
    private string? fehler;

    private static string KanalText(NachrichtKanal kanal) => kanal switch
    {
        NachrichtKanal.PUSH => "Push",
        NachrichtKanal.EMAIL => "E-Mail",
        _ => kanal.ToString(),
    };

    /// "—" bei leerer Liste: Ein leeres Feld sieht aus wie ein Darstellungsfehler, ein
    /// Gedankenstrich sagt "hier steht nichts".
    private static string KanaeleText(NachrichtDto n) =>
        n.Kanaele.Length == 0 ? "—" : string.Join(", ", n.Kanaele.Select(KanalText));

    /// Alle DTO-Felder ausser `AnhangInhalt` sind ueber die Spaltenauswahl erreichbar.
    /// `AnhangInhalt` traegt die ganze Datei als Base64 - eine Spalte damit stuende als
    /// hunderttausend Zeichen in einer Zeile, speiste die Suche und ginge in den Ausdruck.
    /// Dateiname und MIME-Typ beantworten die Frage "haengt etwas dran?" vollstaendig.
    private static List<Spalte<NachrichtDto>> Spalten =>
    [
        new("Betreff", n => n.Betreff),
        new("Kanäle", KanaeleText),
        new("Empfänger", n => n.Empfaenger.Count.ToString(), Sortwert: n => n.Empfaenger.Count),
        new("Zustellung", n => Zustellzahlen.Aus(n.Zustellungen).Kurztext),
        new("Versendet am", n => Anzeige.Zeitpunkt(n.CreatedAt), Sortwert: n => n.CreatedAt),
        // `ImmerSuchen`: Die Suche trifft Betreff und Text unabhaengig davon, ob die
        // Spalte sichtbar ist - die ausdrueckliche Ausnahme zur Regel "eine
        // ausgeblendete Spalte darf nicht filtern".
        new("Text", n => n.Text, StandardVerborgen: true, ImmerSuchen: true),
        new("Id", n => n.Id.ToString(), StandardVerborgen: true, Sortwert: n => n.Id),
        new("Erstellt von", n => n.ErstelltVonUserId?.ToString() ?? "–", StandardVerborgen: true,
            Sortwert: n => n.ErstelltVonUserId),
        new("Zustellung begonnen", n => n.ZustellungGestartetAm is { } t ? Anzeige.Zeitpunkt(t) : "–",
            StandardVerborgen: true, Sortwert: n => n.ZustellungGestartetAm),
        new("Zustellung beendet", n => n.ZustellungBeendetAm is { } t ? Anzeige.Zeitpunkt(t) : "–",
            StandardVerborgen: true, Sortwert: n => n.ZustellungBeendetAm),
        new("Anhang", n => n.AnhangDateiname ?? "–", StandardVerborgen: true),
        new("Anhang-Typ", n => n.AnhangMimeType ?? "–", StandardVerborgen: true),
    ];

    protected override Task OnInitializedAsync() => Laden();

    private async Task Laden()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => nachrichten = await Api.Nachrichten());
        laeuft = false;
    }

    /// Ueber den gemeinsamen `RueckfrageDialog` - dieselbe Machart wie das Bereinigen des
    /// Protokolls. `ErfolgsMeldung` bleibt LEER, weil die Zahl erst nach dem Aufruf
    /// feststeht und der Dialog sie nicht kennen kann; `Rueckmeldung.Erfolg("")` zeigt
    /// nichts, und die Seite meldet selbst.
    private Task Bereinigen()
    {
        var parameter = new DialogParameters<RueckfrageDialog>
        {
            {
                x => x.Frage,
                "Alle Nachrichten, die älter als drei Monate sind, werden samt Zustellprotokoll "
                + "entfernt — auch aus den Postfächern der Mitglieder. Das lässt sich nicht "
                + "rückgängig machen."
            },
            { x => x.Tun, AufraeumenUndMelden },
            { x => x.ErfolgsMeldung, "" },
            { x => x.KnopfText, "Bereinigen" },
        };
        return DialogService.ZeigenUndNeuLaden("Nachrichten bereinigen", parameter, Laden);
    }

    /// Die Meldung nennt die Zahl und unterscheidet Einzahl von Mehrzahl. Bei null Treffern
    /// steht ausdruecklich, dass nichts zu tun war: Ein stiller Erfolg liesse offen, ob der
    /// Knopf ueberhaupt etwas getan hat.
    private async Task AufraeumenUndMelden()
    {
        var ergebnis = await Api.NachrichtenBereinigen();
        Rueckmeldung.Erfolg(ergebnis.Geloescht switch
        {
            0 => "Nichts zu bereinigen: keine Nachricht ist älter als drei Monate.",
            1 => "1 Nachricht entfernt.",
            var n => $"{n} Nachrichten entfernt.",
        });
    }
}
