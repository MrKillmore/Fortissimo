using Fortissimo.Shared;
using Fortissimo.Web.Auth;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using MudBlazor;

namespace Fortissimo.Web.Layout;

/// Die Modulgliederung der Verwaltung - die einzige Stelle, an der sie definiert ist, und
/// das soll so bleiben: Jede kuenftige Verwaltungsseite traegt sich in NavGruppen ein,
/// nirgends sonst. Die Symbole kommen aus Icons.Material.Filled ("Material wie es kommt").
public partial class VerwaltungNavigation
{
    public sealed record NavPunkt(string Text, string Ziel, bool NurAdmin = false);

    /// <param name="Ziel">
    /// Wohin der Punkt selbst fuehrt - **oder `null` fuer einen reinen Sammelzweig**, der
    /// keine eigene Seite hat ("Stammdaten", "Admin"). Ein Zweig ohne eigenes Ziel rendert
    /// nur seine Unterpunkte; mit Ziel steht er als erster Eintrag darin.
    ///
    /// Gebraucht seit der Neuordnung vom 2026-09-20: "Stammdaten" fasst fuenf Pflegelisten
    /// zusammen, und die erste davon heisst "Schlüsseldaten" - ein Selbst-Link truege
    /// denselben Namen wie der Zweig darueber und sagte nicht, was ihn unterscheidet.
    /// </param>
    public sealed record NavGruppe(string Text, string? Ziel, string Symbol)
    {
        public IReadOnlyList<NavPunkt> Unterpunkte { get; init; } = [];
    }

    /// Die Reihenfolge ist eine Entscheidung des Nutzers vom 2026-09-20, keine gewachsene:
    /// Was am haeufigsten gebraucht wird, steht oben; die Pflegelisten sammeln sich unter
    /// "Stammdaten", die beiden Administratorseiten unter "Admin".
    ///
    /// **Vorher lag es anders**: Terminarten und Kunden hingen unter "Termine", Ausruestung,
    /// Instrumente und Vereinsdaten standen als eigene Hauptpunkte, Benutzer und Protokoll
    /// einzeln am Ende. Aus dreizehn Hauptpunkten sind zehn geworden.
    public static readonly IReadOnlyList<NavGruppe> NavGruppen =
    [
        new("Termine", "/termine", Icons.Material.Filled.Event),
        new("Mitglieder", "/mitglieder", Icons.Material.Filled.Group),
        new("Probenplanung", "/probenreihen", Icons.Material.Filled.EventRepeat),
        // Ein Hauptpunkt, kein Unterpunkt der Probenplanung - er steht nur an dieser Stelle
        // (ausdrueckliche Praezisierung des Nutzers).
        new("Kunden", "/kunden", Icons.Material.Filled.Handshake),
        new("Notenarchiv", "/musikstuecke", Icons.Material.Filled.LibraryMusic),
        new("Kommunikation", "/nachrichten", Icons.Material.Filled.Mail),
        // Ein Punkt, kein aufklappbarer Zweig (Nutzer am 2026-09-16): Er fuehrt in den
        // Dateibrowser, der alle Dateien des Vereins zeigt. Das Hochladen freier Dateien
        // (/dokumente) haengt seither am Knopf "Hochladen" in dessen Werkzeugleiste - es
        // ist eine Handlung, kein zweiter Bestand, und stand als Unterpunkt "Dateien"
        // neben "Dateibrowser" ohne erkennbaren Unterschied.
        new("Dateien", "/dateien", Icons.Material.Filled.Folder),
        // Ein Sammelzweig OHNE eigenes Ziel: Alles darin sind Pflegelisten derselben Art.
        new("Stammdaten", null, Icons.Material.Filled.ListAlt)
        {
            Unterpunkte =
            [
                new("Schlüsseldaten", "/stammdaten"),
                new("Instrumente", "/instrumententypen"),
                new("Terminarten", "/terminarten"),
                new("Ausrüstung", "/ausruestungsgegenstaende"),
            ],
        },
        new("Statistik", "/statistik", Icons.Material.Filled.BarChart),
        // Die Rechte stehen je PUNKT: Die Optionen liest auch die Verwaltung (aendern kann sie
        // dort nichts), die uebrigen Punkte sieht nur der Administrator.
        new("Admin", null, Icons.Material.Filled.AdminPanelSettings)
        {
            Unterpunkte =
            [
                new("Optionen", "/optionen"),
                new("Benutzer", "/benutzer", NurAdmin: true),
                new("Zeitplan", "/zeitplan", NurAdmin: true),
                new("Protokoll", "/protokoll", NurAdmin: true),
            ],
        },
    ];

    [Inject] private AuthenticationStateProvider Zustand { get; set; } = null!;

    // Fuer das Abmelden wird die konkrete Klasse gebraucht: Abmelden() gibt es nur dort,
    // nicht auf der Basisklasse AuthenticationStateProvider. Beide sind in Program.cs
    // registriert, die Basisklasse als Weiterleitung auf dieselbe Instanz.
    [Inject] private FortissimoAuthStateProvider Anmeldung { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    // Beginnt als false, nicht als unbekannter Drittzustand wie bei VerwaltungsWache: Die
    // Admin-Punkte blenden dadurch fuer den Wimpernschlag bis zur Aufloesung kurz AUS statt
    // kurz EIN - die sichere Richtung, weil diese Liste nur Navigation ist (kein Rollengate,
    // das API antwortet ohnehin mit 403). Absichtlich so, nicht zu "vereinheitlichen".
    private bool istAdmin;

    private IEnumerable<NavGruppe> Sichtbare =>
        NavGruppen.Select(g => g with { Unterpunkte = [.. g.Unterpunkte.Where(p => !p.NurAdmin || istAdmin)] });

    protected override async Task OnInitializedAsync()
    {
        var benutzer = (await Zustand.GetAuthenticationStateAsync()).User;
        istAdmin = benutzer.IsInRole(nameof(Role.ADMINISTRATOR));
    }

    /// `Anmeldung.Abmelden()` leert Zugangstoken (Speicher) und Erneuerungstoken
    /// (Browserspeicher), danach zur Anmeldeseite.
    private async Task Abmelden()
    {
        await Anmeldung.Abmelden();
        Navigation.NavigateTo("/anmelden", replace: true);
    }
}
