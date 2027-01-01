using Fortissimo.Shared.Statistik;
using Fortissimo.Web.Api;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class StatistikUebersicht
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    private MitgliederStatistikDto? mitglieder;
    private TerminStatistikDto? termine;
    private ZuverlaessigkeitStatistikDto? zuverlaessigkeit;
    private AusruestungsStatistikDto? ausruestung;
    private NotenarchivStatistikDto? noten;

    /// <summary>The key figures per year, newest first.</summary>
    private List<JahresUeberblickDto>? jahre;

    /// <summary>The year selected by the user.</summary>
    private int jahr;

    /// <summary>Gets the figures of the selected year.</summary>
    private JahresUeberblickDto? Gewaehlt => jahre?.FirstOrDefault(j => j.Jahr == jahr);

    /// Die sechs Bereiche mit ihren Beschreibungen, in dieser Reihenfolge.
    private static readonly (string Ziel, string Titel, string Beschreibung)[] Bereiche =
    [
        ("/statistik/mitglieder", "Mitglieder", "Bestand, Register, Altersstruktur, Ein- und Austritte"),
        ("/statistik/termine", "Termine", "Terminarten, Einnahmen, Besetzung, Kundenentwicklung"),
        ("/statistik/zuverlaessigkeit", "Zuverlässigkeit", "Zusagequoten und wer zugesagt hat, aber fehlte"),
        ("/statistik/probenplanung", "Proben", "Ausfallquoten, Anwesenheit, Ausbildervergütung"),
        ("/statistik/ausruestung", "Ausrüstung", "Bestand, Ausgabe, Anschaffungswert"),
        ("/statistik/notenarchiv", "Notenarchiv", "Repertoire, Genres, Schwierigkeitsgrade"),
    ];

    /// Es gibt keinen Endpunkt "Anzahl Termine" - die Summe der Terminarten ist sie.
    private int? TermineGesamt => termine?.AnzahlNachTerminart.Sum(e => e.Anzahl);

    /// `Quote` ist `double?`: null heisst "es gab nichts zu zaehlen", nicht "null Prozent".
    /// Ein `?? 0` waere hier eine Falschaussage - `Diagrammrechnung.Quote` haelt das fest.
    private string Zusagequote => Diagrammrechnung.Quote(zuverlaessigkeit?.ZusageQuoteGesamt.Quote);

    /// Nacheinander, nicht mit `Task.WhenAll`: Fuenf gleichzeitige Anfragen ueber denselben
    /// HttpClient loesen bei abgelaufenem Token fuenf gleichzeitige Erneuerungen aus.
    ///
    /// **`statistik/probenplanung` wird NICHT geladen** - keine der sechs Kacheln zeigt
    /// eine Probenzahl, und eine Anfrage, die niemand liest, ist eine Anfrage zu viel.
    protected override async Task OnInitializedAsync()
    {
        // Jede Auswertung faellt fuer sich aus: `NotfallsNichts` liefert `null`, die Kachel
        // zeigt "—", die uebrigen Zahlen stehen weiter, und die sechs Karten darunter
        // fuehren trotzdem in die Einzelauswertungen, wo der Ausfall gemeldet wird. Breit
        // gefangen, weil ein Netzwerkfehler kein `ApiFehler` ist und an einem engeren Fang
        // vorbeiliefe.
        mitglieder = await Ladehelfer.NotfallsNichts(Api.StatistikMitglieder());
        termine = await Ladehelfer.NotfallsNichts(Api.StatistikTermine());
        zuverlaessigkeit = await Ladehelfer.NotfallsNichts(Api.StatistikZuverlaessigkeit());
        ausruestung = await Ladehelfer.NotfallsNichts(Api.StatistikAusruestung());
        noten = await Ladehelfer.NotfallsNichts(Api.StatistikNotenarchiv());

        jahre = await Ladehelfer.NotfallsNichts(Api.StatistikJahre());
        // Vorbelegt ist das laufende Jahr. Ein versehentlich schon als durchgefuehrt gefuehrter
        // Termin des naechsten Jahres darf es nicht verdraengen.
        var laufend = Anzeige.NachBerlin(DateTime.UtcNow).Year;
        jahr = jahre?.Any(j => j.Jahr == laufend) == true ? laufend : jahre?.FirstOrDefault()?.Jahr ?? 0;
    }
}
