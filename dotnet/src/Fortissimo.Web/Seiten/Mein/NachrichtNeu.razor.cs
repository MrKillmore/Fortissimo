using Fortissimo.Shared;
using Fortissimo.Shared.Mein;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Mein;

[Authorize]
public partial class NachrichtNeu
{
    // Voll qualifiziert: "Api" ist zugleich der Namensraum (Fortissimo.Web.Api) und die
    // Klasse darin - im Namensraum Fortissimo.Web.Seiten.Mein (ebenfalls unter
    // Fortissimo.Web) gewinnt der umschliessende Namensraum vor dem using, der bare
    // Typname waere CS0118.
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    /// Die Empfaengerauswahl ist die gemeinsame Tabelle, nicht eine eigene Liste aus
    /// Kontrollkaestchen - damit gilt hier, was ueberall gelten soll: durchsuchbar, nach
    /// jeder Spalte sortierbar, Spaltenauswahl im Browserspeicher. Adressen und
    /// Telefonnummern gehen ein Mitglied nichts an - der Server liefert sie ohnehin nicht.
    private static readonly IReadOnlyList<Spalte<MeinVerzeichnisEintragDto>> Spalten =
    [
        new("Vorname", m => m.Vorname),
        new("Nachname", m => m.Nachname),
        new("Register", m => m.Register?.Wert ?? ""),
    ];

    // Kanaele und EmpfaengerMitgliedIds stehen von Anfang an auf einem gueltigen Stand
    // (PUSH bzw. leere Liste) und werden bei jeder Interaktion sofort nachgezogen - sonst
    // wertet DataAnnotationsValidator das Formular staendig als ungueltig und OnValidSubmit
    // feuert nie, egal was in Betreff/Text steht.
    private readonly CreateMeineNachrichtDto formular = new() { Kanaele = [NachrichtKanal.PUSH], EmpfaengerMitgliedIds = [] };

    private List<MeinVerzeichnisEintragDto> verzeichnis = [];
    private HashSet<MeinVerzeichnisEintragDto> auswahl = [];
    private bool laeuft = true;
    private bool sendet;
    private string? fehler;

    private bool PerEmail
    {
        get => formular.Kanaele.Contains(NachrichtKanal.EMAIL);
        set => formular.Kanaele = value ? [NachrichtKanal.PUSH, NachrichtKanal.EMAIL] : [NachrichtKanal.PUSH];
    }

    /// Der dritte Pflichtwert fuer `FormularSeite.Pflichtfelder`: Er ist `null`, solange
    /// niemand ausgewaehlt ist, und sperrt damit den Knopf - wortgleich zur
    /// Verwaltungsfassung (NachrichtVerfassen.razor.cs). `Pflichtfeld.Fehlt` prueft auf
    /// `string.IsNullOrWhiteSpace`; eine nicht leere Zeichenkette heisst "erfuellt".
    private string? Auswahlfehlt => auswahl.Count == 0 ? null : "ok";

    protected override Task OnInitializedAsync() => Laden();

    private async Task Laden()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => verzeichnis = await Api.Verzeichnis());
        laeuft = false;
    }

    /// "Alle" waehlt das ganze geladene Verzeichnis, nicht die gerade in der Tabelle
    /// gefilterten Zeilen - die Suche lebt allein in der Tabelle und ist von hier aus gar
    /// nicht sichtbar. Sonst verschickt jemand an drei Leute, weil noch ein Suchbegriff im
    /// Feld stand.
    private void AlleWaehlen() => SetzeAuswahl(new HashSet<MeinVerzeichnisEintragDto>(verzeichnis));

    private void KeineWaehlen() => SetzeAuswahl([]);

    /// FALLE: `MudTable<T>.SelectedItems` (MudBlazor 9.9.0) prueft beim Setzen nur
    /// Referenzgleichheit und loest sonst bedingungslos erneut `SelectedItemsChanged` aus.
    /// Legte diese Methode hier eine Kopie an (`[.. neu]`), waere die zurueckgereichte
    /// Menge nie referenzgleich mit dem, was als naechstes nach unten fliesst - eine
    /// Endlosschleife sich aufschaukelnder Aktualisierungen, die den Lauf haengen laesst.
    /// Die Referenz unveraendert zu uebernehmen durchbricht das.
    private Task AuswahlGeaendert(HashSet<MeinVerzeichnisEintragDto> neu)
    {
        SetzeAuswahl(neu);
        return Task.CompletedTask;
    }

    private void SetzeAuswahl(HashSet<MeinVerzeichnisEintragDto> neu)
    {
        auswahl = neu;
        formular.EmpfaengerMitgliedIds = neu.Select(m => m.Id).ToList();
    }

    /// Signatur `Task&lt;bool&gt;`, weil `FormularSeite.Speichern` sie verlangt - der
    /// Rueckgabewert wird dort nicht ausgewertet (die Seite navigiert selbst), er haelt nur
    /// dieselbe Methode auch fuer einen Dialog verwendbar.
    ///
    /// Ohne gewaehlten Empfaenger geht nichts hinaus: `Pflichtfelder` kennt nur
    /// Zeichenketten, und eine leere Auswahl waere sonst erst am Serverfehler zu merken.
    private async Task<bool> Senden()
    {
        if (auswahl.Count == 0) return false;
        sendet = true;
        try
        {
            await Api.SendeNachricht(formular);
            Rueckmeldung.Erfolg("Nachricht versendet.");
            Navigation.NavigateTo("/mein/nachrichten");
            return true;
        }
        catch (ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
            return false;
        }
        finally
        {
            sendet = false;
        }
    }
}
