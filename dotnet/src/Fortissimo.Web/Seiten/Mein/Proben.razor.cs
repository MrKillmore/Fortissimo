using Fortissimo.Shared.Mein;
using Fortissimo.Web.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Mein;

[Authorize]
public partial class Proben
{
    // Voll qualifiziert: "Api" ist zugleich Namensraum und Klasse darin - unterhalb von
    // Fortissimo.Web gewinnt der umschliessende Namensraum vor dem using, der bare
    // Typname waere CS0118.
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    /// MeineProbenDto.Wochentag ist 0-basiert ab Sonntag.
    private static readonly string[] Wochentage =
        ["Sonntag", "Montag", "Dienstag", "Mittwoch", "Donnerstag", "Freitag", "Samstag"];

    private List<MeineProbenDto> proben = [];
    private bool laeuft = true;
    private string? fehler;

    protected override Task OnInitializedAsync() => Laden();

    private async Task Laden()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => proben = await Api.MeineProben());
        laeuft = false;
    }

    /// Wochentag, Zeitspanne und Probenort einer Reihe, getrennt durch " · " - nur die
    /// vorhandenen Teile, ohne haengenden Trenner, wenn einer fehlt.
    ///
    /// Nimmt die Reihe als Argument, seit es mehrere sein koennen: Als Eigenschaft ueber
    /// `proben` haette sie sich auf eine einzige bezogen.
    private static string Kopfzeile(MeineProbenDto reihe)
    {
        List<string> teile = [];
        // Bereichspruefung statt blindem Zugriff: ein unerwarteter Serverwert darf
        // beim Rendern nicht IndexOutOfRange werfen.
        if (reihe.Wochentag is { } wochentag && wochentag is >= 0 and < 7) teile.Add(Wochentage[wochentag]);

        var zeitspanne = reihe.Startzeit is not null && reihe.Endzeit is not null
            ? $"{reihe.Startzeit}–{reihe.Endzeit}"
            : reihe.Startzeit ?? reihe.Endzeit;
        if (zeitspanne is not null) teile.Add(zeitspanne);

        if (reihe.Probenort is not null) teile.Add(reihe.Probenort);
        return string.Join(" · ", teile);
    }
}
