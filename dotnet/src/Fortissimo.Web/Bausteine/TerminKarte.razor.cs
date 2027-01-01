using Fortissimo.Shared;
using Fortissimo.Shared.Mein;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Bausteine;

/// Eine Zusage als Karte, nicht als Tabellenzeile - die Terminliste ist die Seite, die auf
/// dem Handy am haeufigsten benutzt wird, und eine Zeile mit elf Spalten ist dort
/// unbrauchbar. Die Tabellenregeln (durchsuchbar, sortierbar, ...) gelten fuer `Tabelle`;
/// hier gibt es keine Tabelle.
public partial class TerminKarte
{
    [Parameter, EditorRequired] public MeinTerminDto Eintrag { get; set; } = null!;

    /// Solange die eigene Antwort unterwegs ist - sperrt beide Knoepfe, nicht nur den
    /// gedrueckten, damit nicht zwei widerspruechliche Anfragen gleichzeitig laufen.
    [Parameter] public bool Laeuft { get; set; }

    [Parameter] public EventCallback<ZusageStatus> OnAntwort { get; set; }
    [Parameter] public EventCallback OnKalender { get; set; }

    private static readonly Dictionary<ZusageStatus, string> StatusText = new()
    {
        [ZusageStatus.OFFEN] = "Noch nicht beantwortet",
        [ZusageStatus.ZUGESAGT] = "Zugesagt",
        [ZusageStatus.ABGESAGT] = "Abgesagt",
    };

    // Der Zustand haengt nie allein an der Farbe (`StatusText` oben wird immer
    // mitgerendert) - die Farbe ist nur die zusaetzliche Verstaerkung.
    private static readonly Dictionary<ZusageStatus, Color> StatusFarbe = new()
    {
        [ZusageStatus.OFFEN] = Color.Warning,
        [ZusageStatus.ZUGESAGT] = Color.Success,
        [ZusageStatus.ABGESAGT] = Color.Error,
    };

    /// Dauer gesamt / Dauer Auftritt, nur was gesetzt ist - `null`, wenn keins der beiden
    /// Felder gesetzt ist, damit nichts angehaengt wird.
    ///
    /// **Kurzform seit der Straffung vom 2026-09-15**: „150 Min." statt „Dauer gesamt:
    /// 150 Min.". Der Wert steht jetzt hinter Terminart und Datum in derselben Zeile, und
    /// dort traegt die Beschriftung nichts bei - eine Minutenangabe an einem Termin ist
    /// eine Dauer. Nur wenn BEIDE Werte da sind, braucht es die Unterscheidung, und dann
    /// steht sie am kuerzeren Ende: „150 Min., davon 90 Min. Auftritt".
    private string? Dauer
    {
        get
        {
            var gesamt = Eintrag.Termin.DauerGesamtMinuten;
            var auftritt = Eintrag.Termin.DauerAuftrittMinuten;
            return (gesamt, auftritt) switch
            {
                ({ } g, { } a) => $"{g} Min., davon {a} Min. Auftritt",
                ({ } g, null) => $"{g} Min.",
                (null, { } a) => $"{a} Min. Auftritt",
                _ => null,
            };
        }
    }

    private static string MitUhrzeit(string ort, string? uhrzeit) => uhrzeit is null ? ort : $"{ort} · {uhrzeit}";
}
