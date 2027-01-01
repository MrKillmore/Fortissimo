using Fortissimo.Shared.Musikstuecke;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class Musikstuecke
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    private List<MusikstueckDto> stuecke = [];
    private List<StammdatenWertDto> genres = [];
    private List<StammdatenWertDto> vortragsarten = [];
    private bool laeuft = true;
    private string? fehler;

    /// Vorbelegt mit „Alle Stücke" - dem bisherigen Zustand der Seite.
    private Notenauswahl auswahl = Notenauswahl.Alle;

    /// Nimmt die gemerkte Vorauswahl aus dem Listenstand zurueck - die Gegenrichtung zu
    /// `Vorauswahl` an der Tabelle.
    ///
    /// Ein unlesbarer Wert (Rest aus einer frueheren Fassung) wird stillschweigend
    /// uebergangen, dann gilt die Vorbelegung "Alle Stuecke": dieselbe Nachsicht, die
    /// `Tabelle` bei Sortierspalte und Zeilenzahl uebt und `/mitglieder` bei seinem Status.
    private void VorauswahlSetzen(string? gemerkt)
    {
        if (Enum.TryParse<Notenauswahl>(gemerkt, out var wert)) auswahl = wert;
    }

    /// Gefiltert wird im Browser, nicht auf dem Server: Die Seite hat den ganzen Bestand
    /// ohnehin geladen (Suche und Sortierung der Tabelle arbeiten darauf), und ein zweiter
    /// Abruf je Umschaltung brächte nur Wartezeit.
    private List<MusikstueckDto> Gefiltert => [.. Notenfilter.Anwenden(stuecke, auswahl)];

    private int Anzahl(Notenauswahl a) => Notenfilter.Anwenden(stuecke, a).Count();

    /// Beide Fälle brauchen einen eigenen Satz: Ein leeres Archiv ist etwas anderes als
    /// ein Archiv, in dem nur nichts im Repertoire steht - und im zweiten Fall hilft der
    /// Hinweis, dass die Angabe am Stück gepflegt wird.
    private string LeerText => auswahl == Notenauswahl.Repertoire
        ? "Kein Musikstück ist als Repertoire gekennzeichnet."
        : "Noch keine Musikstücke angelegt.";

    private string GenreText(MusikstueckDto s) =>
        s.GenreId is not { } id ? "–" : genres.FirstOrDefault(g => g.Id == id)?.Wert ?? $"#{id}";

    private string VortragsartText(MusikstueckDto s) =>
        vortragsarten.FirstOrDefault(v => v.Id == s.VortragsartId)?.Wert ?? $"#{s.VortragsartId}";

    private List<Spalte<MusikstueckDto>> Spalten =>
    [
        new("Titel", s => s.Titel),
        // Arrangeur, wenn kein Komponist erfasst ist - bei Blasmusik ist oft nur der
        // Bearbeiter bekannt.
        new("Komponist/Arrangeur", s => s.Komponist ?? s.Arrangeur ?? "–"),
        new("Genre", GenreText),
        new("Vortragsart", VortragsartText),
        new("Repertoire", s => s.Repertoire ? "Ja" : "Nein"),
        new("Schwierigkeitsgrad", s => s.Schwierigkeitsgrad?.ToString() ?? "–",
            Sortwert: s => s.Schwierigkeitsgrad),
        new("Komponist", s => s.Komponist ?? "–", StandardVerborgen: true),
        // ImmerSuchen: Ohne diese Kennzeichnung waere Verlag gar nicht suchbar und
        // Arrangeur nur dann, wenn kein Komponist erfasst ist.
        new("Arrangeur", s => s.Arrangeur ?? "–", StandardVerborgen: true, ImmerSuchen: true),
        new("Verlag", s => s.Verlag ?? "–", StandardVerborgen: true, ImmerSuchen: true),
        new("Dauer", s => s.DauerMinuten is { } m ? $"{m} min" : "–", StandardVerborgen: true,
            Sortwert: s => s.DauerMinuten),
        new("Taktart", s => s.Taktart ?? "–", StandardVerborgen: true),
        new("Tonart", s => s.Tonart ?? "–", StandardVerborgen: true),
        new("Angelegt", s => Fortissimo.Web.Common.Anzeige.Zeitpunkt(s.CreatedAt), StandardVerborgen: true,
            Sortwert: s => s.CreatedAt),
    ];

    /// Als Methodengruppe, nicht als Lambda im Markup: `Kennung="@(s => s.Id)"` ergibt
    /// CS8917 ("Der Delegattyp konnte nicht abgeleitet werden") - der Razor-Compiler kennt
    /// den Zieltyp eines generischen Parameters an dieser Stelle nicht.
    private static int KennungVon(MusikstueckDto s) => s.Id;

    protected override async Task OnInitializedAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            stuecke = await Api.Musikstuecke();
            genres = await Api.Stammdaten("notengattungen", auchInaktive: true);
            vortragsarten = await Api.Stammdaten("vortragsarten", auchInaktive: true);
        });
        laeuft = false;
    }

    private void Oeffnen(MusikstueckDto s) => Navigation.NavigateTo($"/musikstuecke/{s.Id}/bearbeiten");
}
