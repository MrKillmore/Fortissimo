using System.Globalization;
using Fortissimo.Shared.Statistik;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class KundeStatistik
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    [Parameter, EditorRequired] public int KundeId { get; set; }

    private KundeAuftrittsStatistikDto? bilanz;
    private bool laeuft = true;
    private string? fehler;

    /// Die beiden Datumsangaben kommen als volle ISO-Zeichenkette aus dem Backend
    /// ("2019-05-04T00:00:00.000Z", erzeugt von `StatistikKunde.ZuIsoString`), nicht als
    /// DateTime - gemeint ist ein Kalendertag, kein Zeitpunkt. Deshalb hier auf die ersten
    /// zehn Zeichen zuschneiden statt ueber Anzeige.Zeitpunkt umrechnen: Eine Umrechnung der
    /// UTC-Mitternacht nach Europe/Berlin verschoebe den Tag.
    private static string Tagesdatum(string? iso)
    {
        if (string.IsNullOrWhiteSpace(iso)) return "–";
        return DateTime.TryParseExact(iso[..Math.Min(10, iso.Length)], "yyyy-MM-dd",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var tag)
            ? Anzeige.Tagesdatum(tag)
            : "–";
    }

    private IReadOnlyList<Balken> JeJahrAnzahl =>
        [.. (bilanz?.JeJahr ?? []).Select(j => new Balken(j.Jahr.ToString(), j.Anzahl))];

    /// In vollen Euro: Die Balkenliste rechnet mit ganzen Zahlen, und Cent-genaue Balken
    /// waeren fuer einen Jahresumsatz ohnehin Scheingenauigkeit.
    ///
    /// MidpointRounding.AwayFromZero ist hier nicht schmueckend: .NETs Math.Round rundet den
    /// Mittelpunkt vorgabeweise zur GERADEN Zahl - 63450 Cent ergaeben damit 634 € statt der
    /// kaufmaennisch erwarteten 635 €. Dieselbe Ueberlegung steht in
    /// Fortissimo.Api/Rechnungen/Steuer.cs.
    private IReadOnlyList<Balken> JeJahrUmsatz =>
        [.. (bilanz?.JeJahr ?? []).Select(j => new Balken(j.Jahr.ToString(),
            (int)Math.Round(j.UmsatzCent / 100.0, MidpointRounding.AwayFromZero)))];

    private IReadOnlyList<Balken> JeTerminart =>
        [.. (bilanz?.JeTerminart ?? []).Select(t => new Balken(t.Label, t.Anzahl))];

    protected override async Task OnParametersSetAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => bilanz = await Api.KundeStatistik(KundeId));
        laeuft = false;
    }
}
