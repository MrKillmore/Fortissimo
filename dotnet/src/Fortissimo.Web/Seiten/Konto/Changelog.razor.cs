using System.Globalization;
using Fortissimo.Shared;
using Fortissimo.Shared.Version;
using Fortissimo.Web.Api;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace Fortissimo.Web.Seiten.Konto;

/// "Was ist neu": der Aenderungsverlauf je Version, wie tools/release.sh ihn aus den
/// Commit-Nachrichten schreibt. Die Nummer kommt ueber GET /version von der laufenden
/// Installation und nicht aus dem Build der Oberflaeche.
public partial class Changelog
{
    // Voll qualifiziert: "Api" ist zugleich der Namensraum (Fortissimo.Web.Api) und die
    // Klasse darin - der bare Typname waere CS0118.
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    [Inject] private AuthenticationStateProvider Zustand { get; set; } = null!;

    private VersionsInfo? info;
    private ChangelogAbschnitt[]? verlauf;
    private bool laeuft = true;
    private string? fehler;

    /// Wohin der einzige Rueckweg der Seite fuehrt. Beginnt als false: Bis der
    /// Anmeldezustand aufgeloest ist, steht der Weg in den Mitgliederbereich da - die
    /// Richtung, die jedem offensteht.
    private bool darfVerwalten;

    protected override async Task OnInitializedAsync()
    {
        var benutzer = (await Zustand.GetAuthenticationStateAsync()).User;
        darfVerwalten = benutzer.IsInRole(nameof(Role.ADMINISTRATOR)) || benutzer.IsInRole(nameof(Role.VERWALTUNG));

        // Zwei Abrufe, weil der Verlauf seit dem 2026-09-18 eine Anmeldung verlangt und
        // die Nummer nicht: Sie steht auch dann in der Kopfzeile, wenn der Verlauf fehlt.
        fehler = await Ladehelfer.Fehlermeldung(
            async () =>
            {
                info = await Api.Version();
                verlauf = await Api.Changelog();
            },
            "Die Versionsinformation konnte nicht geladen werden.");
        laeuft = false;
        await MerkeAlsGesehen();
    }

    /// Meldet dem Server, dass der Benutzer die Seite gesehen hat, damit der Hinweis nach einer
    /// Aenderung nicht wiederkommt. Nur wenn der Verlauf wirklich geladen wurde, und ein Fehler
    /// bleibt still: Dann kommt der Hinweis eben beim naechsten Mal noch einmal.
    private async Task MerkeAlsGesehen()
    {
        if (verlauf is null) return;
        try { await Api.NeuigkeitenGesehen(); }
        catch (Exception) { /* siehe oben */ }
    }

    private static string Ueberschrift(ChangelogAbschnitt abschnitt) =>
        Datum(abschnitt.Datum) is { } tag ? $"Version {abschnitt.Version} · {tag}" : $"Version {abschnitt.Version}";

    /// Das Datum steht als reines Kalenderdatum in CHANGELOG.md ("2026-09-09") - also
    /// parsen und ueber `Anzeige.Tagesdatum` ausgeben, nicht ueber `Anzeige.Zeitpunkt`:
    /// Eine Umrechnung nach Europe/Berlin verschoebe den Tag.
    ///
    /// Was sich nicht lesen laesst, kommt unveraendert auf den Schirm - eine von Hand
    /// nachgebesserte Datei soll die Seite nicht um ihren Verlauf bringen.
    private static string? Datum(string? iso)
    {
        if (string.IsNullOrWhiteSpace(iso)) return null;
        return DateTime.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var tag)
            ? Anzeige.Tagesdatum(tag)
            : iso;
    }
}
