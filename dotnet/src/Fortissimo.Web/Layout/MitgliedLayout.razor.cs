using Fortissimo.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using MudBlazor;

namespace Fortissimo.Web.Layout;

public partial class MitgliedLayout
{
    private sealed record ReiterEintrag(string Ziel, string Symbol, string Text);

    /// **Kurze Aufschriften, keine Sätze** (Nutzer am 2026-09-19: "in der Mein-Bereich-Ansicht
    /// ist das Menü zu breit geworden - entweder müssen wir die Begriffe kürzen oder nur mit
    /// Symbolen arbeiten"). Mit dem Notenreiter sind es sechs Reiter; auf 390 px stehen je
    /// Reiter 65 px zur Verfügung, und "Nachrichten" allein braucht mehr.
    ///
    /// Gekürzt statt auf Symbole reduziert: Wer die Anwendung selten benutzt, deutet ein
    /// Symbol nicht zuverlässig - "Post" schon. Auf sehr schmalen Schirmen tritt die
    /// Aufschrift zusätzlich unter das Symbol (app.css, `.fs-tableiste`), statt zu
    /// verschwinden; ein Vorleseprogramm liest sie in jedem Fall.
    private static readonly List<ReiterEintrag> Reiter =
    [
        new("/mein/termine", Icons.Material.Filled.Event, "Termine"),
        new("/mein/proben", Icons.Material.Filled.MusicNote, "Proben"),
        new("/mein/noten", Icons.Material.Filled.LibraryMusic, "Noten"),
        new("/mein/profil", Icons.Material.Filled.Person, "Profil"),
        new("/mein/nachrichten", Icons.Material.Filled.MailOutline, "Post"),
    ];

    /// Wohin der Verwaltungsreiter fuehrt. Ein Reiter auf eine fehlende Route waere eine
    /// Sackgasse - MitgliedLayoutTests.Der_Verwaltungsreiter_zeigt_auf_eine_vorhandene_Route
    /// haelt deshalb fest, dass das Ziel wirklich existiert.
    public const string VerwaltungsEinstieg = "/mitglieder";

    /// Der fuenfte Reiter, nur fuer ADMINISTRATOR und VERWALTUNG.
    private static readonly ReiterEintrag VerwaltungsReiter =
        new(VerwaltungsEinstieg, Icons.Material.Filled.Dashboard, "Verw.");

    private IEnumerable<ReiterEintrag> SichtbareReiter =>
        darfVerwalten ? Reiter.Append(VerwaltungsReiter) : Reiter;

    // Voll qualifiziert: "Api" ist zugleich der Namensraum (Fortissimo.Web.Api) und die
    // Klasse darin - im Namensraum Fortissimo.Web.Layout gewinnt der umschliessende
    // Namensraum vor dem using, der bare Typname waere CS0118.
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    [Inject] private AuthenticationStateProvider Zustand { get; set; } = null!;

    /// Wer keine Verwaltungsrolle hat, darf den Reiter nicht einmal sehen - er fuehrte ihn
    /// nur auf das Rollengate der VerwaltungsWache und von dort zurueck hierher.
    private bool darfVerwalten;

    private int OffeneZusagen;

    /// Genau die Signatur, die Seiten/Mein/Termine.razor.cs als
    /// `[CascadingParameter] Func<Task>? AbzeichenNeu` erwartet - die Terminseite ruft sie
    /// nach einer gegebenen Antwort auf, damit das Abzeichen nicht veraltet stehen bleibt.
    private Func<Task> AbzeichenNeu => LadeZaehler;

    protected override async Task OnInitializedAsync()
    {
        var benutzer = (await Zustand.GetAuthenticationStateAsync()).User;
        darfVerwalten = benutzer.IsInRole(nameof(Role.ADMINISTRATOR)) || benutzer.IsInRole(nameof(Role.VERWALTUNG));
        await LadeZaehler();
    }

    /// Zaehlt Zusagen mit `Status == OFFEN && AntwortMoeglich` - beide Bedingungen, sonst
    /// blinkt das Abzeichen fuer Termine, deren Frist laengst abgelaufen ist. Schlaegt der
    /// Abruf fehl, bleibt das Abzeichen bei seinem letzten Stand: Ein Fehler hier darf das
    /// gesamte Layout nicht blockieren, dafuer gibt es die Ladezustaende der einzelnen Seiten.
    ///
    /// Bewusst `catch (Exception)`, nicht nur `ApiFehler`: Ein Netzwerkfehler
    /// (`HttpRequestException`, ein Timeout als `TaskCanceledException`) oder eine
    /// fehlgeschlagene Deserialisierung liefe an einem engeren Fang vorbei, und es gibt im
    /// gesamten Projekt kein `<ErrorBoundary>` - eine unbehandelte Ausnahme risse das
    /// gesamte Layout um.
    private async Task LadeZaehler()
    {
        try
        {
            var termine = await Api.MeineTermine();
            OffeneZusagen = termine.Count(t => t.Status == ZusageStatus.OFFEN && t.AntwortMoeglich);
        }
        catch (Exception)
        {
            // Bewusst verschluckt, siehe Kommentar oben.
        }
        StateHasChanged();
    }
}
