using System.Globalization;
using Fortissimo.Shared.Statistik;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class StatistikMitglieder
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    private MitgliederStatistikDto? daten;
    private bool laeuft = true;
    private string? fehler;

    /// Feste Kultur wie in `Common/Anzeige.cs`: Ein Test laeuft ohne Program.cs, und unter
    /// `LC_ALL=en_US.UTF-8` staende hier "12.4 J." statt "12,4 J.".
    private static readonly CultureInfo De = new("de-DE");

    /// `null` heisst "kein Mitglied hat ein Eintrittsdatum", nicht "null Jahre".
    private static string Zugehoerigkeit(MitgliederStatistikDto d) =>
        d.DurchschnittlicheZugehoerigkeitsjahre is { } j ? string.Format(De, "{0:N1} J.", j) : "—";

    private static IReadOnlyList<Verlaufspunkt> Nettobestand(MitgliederStatistikDto d) =>
        [.. d.MitgliederEntwicklung.Select(e => new Verlaufspunkt(e.Jahr.ToString(), e.Nettobestand))];

    private static IReadOnlyList<Balken> Eintritte(MitgliederStatistikDto d) =>
        [.. d.MitgliederEntwicklung.Select(e => new Balken(e.Jahr.ToString(), e.Eintritte))];

    private static IReadOnlyList<Balken> Austritte(MitgliederStatistikDto d) =>
        [.. d.MitgliederEntwicklung.Select(e => new Balken(e.Jahr.ToString(), e.Austritte))];

    protected override async Task OnInitializedAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => daten = await Api.StatistikMitglieder());
        laeuft = false;
    }
}
