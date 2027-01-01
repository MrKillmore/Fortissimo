using Fortissimo.Shared.Statistik;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class StatistikNotenarchiv
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    private NotenarchivStatistikDto? daten;
    private bool laeuft = true;
    private string? fehler;

    /// "Nur im Archiv" ist die Differenz - es gibt dafuer kein eigenes Feld.
    private static int NichtImRepertoire(NotenarchivStatistikDto d) => d.Gesamtanzahl - d.RepertoireAnzahl;

    /// Zwei Teile EINES Ganzen: Der Gesamtbestand teilt sich in Repertoire und Archiv, und
    /// genau deshalb traegt der Ring in seiner Mitte die Gesamtanzahl.
    private static IReadOnlyList<Balken> RepertoireUndArchiv(NotenarchivStatistikDto d) =>
    [
        new("Im Repertoire", d.RepertoireAnzahl),
        new("Nur im Archiv", NichtImRepertoire(d)),
    ];

    protected override async Task OnInitializedAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => daten = await Api.StatistikNotenarchiv());
        laeuft = false;
    }
}
