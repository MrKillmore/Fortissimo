using Fortissimo.Shared.Statistik;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class StatistikTermine
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    private TerminStatistikDto? daten;
    private bool laeuft = true;
    private string? fehler;

    /// Es gibt keinen Endpunkt "Anzahl Termine" - die Summe der Terminarten ist sie
    /// (dieselbe Rechnung wie auf dem Ueberblick).
    private static int Gesamt(TerminStatistikDto d) => d.AnzahlNachTerminart.Sum(e => e.Anzahl);

    private static int Unterbesetzt(TerminStatistikDto d) =>
        d.Besetzungsgrad.Count(b => !b.VollstaendigBesetzt);

    /// Der Balken traegt den CENT-Betrag (damit die Laengen stimmen), das Label den
    /// lesbaren Euro-Betrag. Achtung: `TerminartUmsatzEintrag` heisst sein Textfeld
    /// `Label`, nicht `Typ`.
    private static IReadOnlyList<Balken> EinnahmenJeTerminart(TerminStatistikDto d) =>
        [.. d.EinnahmenJeTerminartCent.Select(e =>
            new Balken($"{e.Label} · {Anzeige.Euro(e.SummeCent)}", e.SummeCent))];

    /// Zwei feste Kategorien statt einer Verteilung - der Vertrag liefert hier ein Objekt
    /// mit zwei Zahlen, keine Liste.
    private static IReadOnlyList<Balken> Sichtbarkeit(TerminStatistikDto d) =>
    [
        new("Öffentlich", d.AnzahlOeffentlichVsIntern.Oeffentlich),
        new("Intern", d.AnzahlOeffentlichVsIntern.Intern),
    ];

    /// Zwei Verlaeufe aus derselben Form: Termine je Jahr und Neuanfragen je Jahr sind
    /// beide `JahresAnzahlEintrag`. Die Jahreszahl ist ein `int` und damit zeitzonenfrei -
    /// sie braucht keine Umrechnung nach Berlin.
    private static IReadOnlyList<Verlaufspunkt> JeJahr(IEnumerable<JahresAnzahlEintrag> eintraege) =>
        [.. eintraege.Select(e => new Verlaufspunkt(e.Jahr.ToString(), e.Anzahl))];

    protected override async Task OnInitializedAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => daten = await Api.StatistikTermine());
        laeuft = false;
    }
}
