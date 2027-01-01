using Fortissimo.Shared.Json;
using Fortissimo.Shared.Musikstuecke;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class MusikstueckFormular
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    /// `null` heisst anlegen.
    [Parameter] public MusikstueckDto? Stueck { get; set; }

    private IReadOnlyList<Auswahleintrag> genres = [];
    private IReadOnlyList<Auswahleintrag> vortragsarten = [];

    private string titel = "";
    private string komponist = "";
    private string arrangeur = "";
    private string verlag = "";
    private int? genreId;
    private int? vortragsartId;
    private bool repertoire;
    private string schwierigkeitsgrad = "";
    private string dauerMinuten = "";
    private string taktart = "";
    private string tonart = "";
    private string? fehler;

    /// Getrennt von `fehler`: `Speichern()` setzt `fehler` als Erstes auf null - ein
    /// Ladefehler der beiden Auswahlfelder verschwaende damit beim ersten Absenden, obwohl
    /// die Listen weiterhin leer sind.
    private string? ladefehler;

    /// Der zuletzt vorbelegte Datensatz. Ohne ihn belegte `OnParametersSet` die elf Felder
    /// bei JEDEM Parametersatz neu - und Blazor ruft ihn jedes Mal, wenn die Elternseite neu
    /// rendert, auch wenn `Stueck` unveraendert dieselbe Instanz ist. Der getippte Titel war
    /// danach weg.
    private MusikstueckDto? zuletzt;

    protected override void OnParametersSet()
    {
        if (Stueck is not { } s || ReferenceEquals(s, zuletzt)) return;
        zuletzt = s;
        titel = s.Titel;
        komponist = s.Komponist ?? "";
        arrangeur = s.Arrangeur ?? "";
        verlag = s.Verlag ?? "";
        genreId = s.GenreId;
        vortragsartId = s.VortragsartId;
        repertoire = s.Repertoire;
        schwierigkeitsgrad = s.Schwierigkeitsgrad?.ToString() ?? "";
        dauerMinuten = s.DauerMinuten?.ToString() ?? "";
        taktart = s.Taktart ?? "";
        tonart = s.Tonart ?? "";
    }

    protected override async Task OnInitializedAsync()
    {
        // Der Rueckgabewert wird ausgewertet: Fallen die beiden Stammdatenlisten aus,
        // stuenden Genre und Vortragsart sonst als leere Klapplisten da - ohne jede Meldung.
        ladefehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            genres = Auswahleintrag.Aus(await Api.Stammdaten("notengattungen", auchInaktive: true),
                Stueck?.GenreId, w => w.Id, w => w.Aktiv, w => w.Wert, w => w.Sortierung);
            vortragsarten = Auswahleintrag.Aus(await Api.Stammdaten("vortragsarten", auchInaktive: true),
                Stueck?.VortragsartId, w => w.Id, w => w.Aktiv, w => w.Wert, w => w.Sortierung);
        });
    }

    /// Leeres Feld heisst "keine Angabe", eine unbrauchbare Eingabe ist ein Fehler - nicht
    /// stillschweigend null, sonst verschwaende eine vertippte Zahl unbemerkt.
    private static bool VersucheZahl(string eingabe, out int? zahl)
    {
        zahl = null;
        if (string.IsNullOrWhiteSpace(eingabe)) return true;
        if (!int.TryParse(eingabe.Trim(), out var wert)) return false;
        zahl = wert;
        return true;
    }

    private async Task<bool> Speichern()
    {
        fehler = null;
        if (vortragsartId is null)
        {
            fehler = "Bitte eine Vortragsart auswählen.";
            return false;
        }

        if (!VersucheZahl(schwierigkeitsgrad, out var grad) || grad is < 1 or > 9)
        {
            fehler = "Der Schwierigkeitsgrad muss eine Zahl zwischen 1 und 9 sein.";
            return false;
        }

        if (!VersucheZahl(dauerMinuten, out var dauer) || dauer is < 1)
        {
            fehler = "Die Dauer muss eine Zahl ab 1 Minute sein.";
            return false;
        }

        try
        {
            if (Stueck is null)
            {
                var neu = await Api.MusikstueckAnlegen(new CreateMusikstueckDto
                {
                    Titel = titel,
                    Komponist = FeldEingabe.Leer(komponist),
                    Arrangeur = FeldEingabe.Leer(arrangeur),
                    Verlag = FeldEingabe.Leer(verlag),
                    GenreId = genreId,
                    VortragsartId = vortragsartId.Value,
                    Repertoire = repertoire,
                    Schwierigkeitsgrad = grad,
                    DauerMinuten = dauer,
                    Taktart = FeldEingabe.Leer(taktart),
                    Tonart = FeldEingabe.Leer(tonart),
                });
                Rueckmeldung.Erfolg("Musikstück angelegt.");
                // Nach dem Anlegen auf die Bearbeiten-Seite, damit sich gleich Dateien
                // anhaengen lassen.
                Navigation.NavigateTo($"/musikstuecke/{neu.Id}/bearbeiten");
            }
            else
            {
                await Api.MusikstueckAendern(Stueck.Id, Aenderungen(Stueck, grad, dauer));
                Rueckmeldung.Erfolg("Musikstück gespeichert.");
            }

            return true;
        }
        catch (ApiFehler e)
        {
            fehler = e.Message;
            return false;
        }
    }

    private UpdateMusikstueckDto Aenderungen(MusikstueckDto alt, int? grad, int? dauer) => new()
    {
        Titel = FeldEingabe.Geaendert(titel, alt.Titel),
        Komponist = FeldEingabe.Geaendert(komponist, alt.Komponist),
        Arrangeur = FeldEingabe.Geaendert(arrangeur, alt.Arrangeur),
        Verlag = FeldEingabe.Geaendert(verlag, alt.Verlag),
        GenreId = genreId == alt.GenreId ? Feld<int?>.Leer : Feld<int?>.Mit(genreId),
        VortragsartId = vortragsartId == alt.VortragsartId ? Feld<int?>.Leer : Feld<int?>.Mit(vortragsartId),
        Repertoire = repertoire == alt.Repertoire ? Feld<bool?>.Leer : Feld<bool?>.Mit(repertoire),
        Schwierigkeitsgrad = grad == alt.Schwierigkeitsgrad ? Feld<int?>.Leer : Feld<int?>.Mit(grad),
        DauerMinuten = dauer == alt.DauerMinuten ? Feld<int?>.Leer : Feld<int?>.Mit(dauer),
        Taktart = FeldEingabe.Geaendert(taktart, alt.Taktart),
        Tonart = FeldEingabe.Geaendert(tonart, alt.Tonart),
    };
}
