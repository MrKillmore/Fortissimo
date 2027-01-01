using System.Globalization;
using Fortissimo.Shared.Zeitplaene;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

/// <summary>
/// Das Formular, in dem die Verwaltung Schalter und Takt eines automatischen Laufs einstellt.
/// </summary>
public partial class ZeitplanBearbeiten
{
    private const string UhrzeitFormat = "HH:mm";
    private static readonly TimeOnly Mittag = new(12, 0);

    private static readonly (Wochentage Tag, string Name)[] Tage =
    [
        (Wochentage.MONTAG, "Montag"), (Wochentage.DIENSTAG, "Dienstag"), (Wochentage.MITTWOCH, "Mittwoch"),
        (Wochentage.DONNERSTAG, "Donnerstag"), (Wochentage.FREITAG, "Freitag"), (Wochentage.SAMSTAG, "Samstag"),
        (Wochentage.SONNTAG, "Sonntag"),
    ];

    // Voll qualifiziert: "Api" ist zugleich Namensraum und Klasse darin.
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    /// <summary>Gets or sets die Kennung des Laufs aus der Adresse.</summary>
    [Parameter] public string Schluessel { get; set; } = null!;

    private ZeitplanAufgabeDto? aufgabe;
    private bool laeuft = true;
    private string? ladefehler;
    private string? fehler;

    private bool aktiv;
    private Haeufigkeit haeufigkeit = Haeufigkeit.TAEGLICH;
    private Wochentage wochentage = Wochentage.KEIN;
    private int tagImMonat = 1;
    private int intervallStunden = 1;
    private string uhrzeitText = "07:00";

    /// <summary>Der Wert jeder Einstellung des Laufs, wie er gerade im Formular steht; ein Schalter ist 0 oder 1.</summary>
    private readonly Dictionary<string, int> optionswerte = [];

    /// <inheritdoc/>
    protected override async Task OnParametersSetAsync()
    {
        laeuft = true;
        ladefehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            var alle = await Api.Zeitplaene();
            aufgabe = alle.FirstOrDefault(a => a.Schluessel == Schluessel);
        });
        if (aufgabe is not null) Uebernehme(aufgabe);
        laeuft = false;
    }

    private void Uebernehme(ZeitplanAufgabeDto vorlage)
    {
        aktiv = vorlage.Aktiv;
        haeufigkeit = vorlage.Takt.Haeufigkeit;
        wochentage = vorlage.Takt.Wochentage;
        tagImMonat = vorlage.Takt.TagImMonat;
        intervallStunden = vorlage.Takt.IntervallStunden;
        uhrzeitText = vorlage.Takt.Uhrzeit.ToString(UhrzeitFormat, CultureInfo.InvariantCulture);
        optionswerte.Clear();
        foreach (var eintrag in vorlage.Optionen) optionswerte[eintrag.Option.Schluessel] = eintrag.Wert;
    }

    private void Umschalten(Wochentage tag) => wochentage ^= tag;

    /// <summary>Gets den Takt, wie er gerade im Formular steht; eine unlesbare Uhrzeit zählt als Mittag und wird getrennt gemeldet.</summary>
    private Takt Takt => new(haeufigkeit, Uhrzeit ?? Mittag, wochentage, tagImMonat, intervallStunden);

    /// <summary>Gets die eingetippte Uhrzeit; erlaubt sind auch „7:00“, „7.00“ und „18:30:00“.</summary>
    private TimeOnly? Uhrzeit =>
        TimeOnly.TryParse(uhrzeitText?.Trim().Replace('.', ':'), CultureInfo.InvariantCulture, DateTimeStyles.None, out var zeit) ? zeit : null;

    private string Satz => TaktText.Beschreibe(Takt);

    /// <summary>Gets den Hinweis zu einer ungültigen Eingabe, oder <see langword="null"/>, wenn sie in Ordnung ist.</summary>
    private string? Pruefung =>
        haeufigkeit != Haeufigkeit.STUENDLICH && Uhrzeit is null ? "Bitte eine Uhrzeit eintragen, zum Beispiel 18:30." : TaktPruefung.Fehler(Takt);

    /// <summary>Gets den Hinweis zu ungültigen Werten der Einstellungen, oder <see langword="null"/>, wenn sie in Ordnung sind.</summary>
    private string? OptionenFehler =>
        aufgabe is null ? null : LaufOptionPruefung.Fehler([.. aufgabe.Optionen.Select(o => o.Option)], optionswerte);

    /// <summary>Gets die Beschriftung einer Zahl-Einstellung samt Einheit.</summary>
    /// <param name="option">Die Einstellung.</param>
    /// <returns>Die Bezeichnung, mit der Einheit in Klammern, wenn es eine gibt.</returns>
    private static string Etikett(LaufOption option) => option.Einheit is { } einheit ? $"{option.Bezeichnung} ({einheit})" : option.Bezeichnung;

    private async Task<bool> Speichern()
    {
        fehler = Pruefung ?? OptionenFehler;
        if (fehler is not null) return false;

        try
        {
            var optionen = aufgabe!.Optionen.Count == 0
                ? null
                : aufgabe.Optionen.Select(o => new ZeitplanOptionWertDto(o.Option.Schluessel, optionswerte[o.Option.Schluessel])).ToList();
            await Api.SpeichereZeitplan(Schluessel, new UpdateZeitplanDto(aktiv, Takt.Normalisiert(), optionen));
            Rueckmeldung.Erfolg("Zeitplan gespeichert.");
            Navigation.NavigateTo("/zeitplan");
            return true;
        }
        catch (ApiFehler e)
        {
            fehler = e.Message;
            return false;
        }
    }
}
