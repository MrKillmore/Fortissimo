using System.Globalization;
using Fortissimo.Shared;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Shared.Zusagen;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class TerminZusagen
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    [Parameter, EditorRequired] public int TerminId { get; set; }

    /// Meldet der Seite, dass sich die Zahlen geaendert haben - sie fuehrt Kopf und
    /// Reiterzaehler nach.
    [Parameter] public EventCallback Geaendert { get; set; }

    private List<ZusageDto> zusagen = [];
    private List<MitgliedDto> mitglieder = [];

    /// **Ein HashSet, keine Liste.** `SetAnwesenheitDto.MitgliedIds` traegt
    /// `[ArrayEindeutig]`: Eine doppelte Id im Rumpf ergibt eine 400. Und der Sammelwechsel
    /// "Zugesagte abhaken" bildet eine Vereinigungsmenge - genau das, wofuer es ein Set gibt.
    private HashSet<int> Anwesende { get; set; } = [];

    private int? anfrageMitgliedId;
    private bool laeuft = true;
    private bool laeuftAktion;

    /// Nur fuer die Aufschrift "Läuft…" am Erinnerungsknopf - `laeuftAktion` sperrt alle
    /// Knoepfe, dieses Feld sagt, WELCHER gerade laeuft.
    private bool erinnert;
    private string? fehler;

    /// Getrennt von `fehler`, das die HAUPTliste traegt: Faellt das Mitgliederverzeichnis
    /// aus, bleibt der Reiter vollstaendig bedienbar - nur das Auswahlfeld "Musiker
    /// anfragen" hat nichts anzubieten, und genau dort steht die Meldung.
    private string? mitgliederfehler;

    private int Offene => zusagen.Count(z => z.Status == ZusageStatus.OFFEN);
    private int Zugesagte => zusagen.Count(z => z.Status == ZusageStatus.ZUGESAGT);

    /// **Gezaehlt werden nur Anwesende MIT Zusagesatz.** `Anwesende` wird beim Laden
    /// ausdruecklich ungefiltert uebernommen, damit Anwesenheiten ohne Zusagesatz
    /// (Altdaten) das naechste Speichern ueberleben - gezaehlt gegen `zusagen.Count`
    /// ergaebe das sonst Saetze wie "5 von 4 anwesend".
    private int AnwesendeMitZusage => zusagen.Count(z => Anwesende.Contains(z.MitgliedId));

    /// Angeboten wird, wer noch KEINE Zusage hat - wer schon angefragt ist, taucht nicht
    /// ein zweites Mal auf.
    private IReadOnlyList<Auswahleintrag> FreieMitglieder =>
    [
        .. mitglieder
            .Where(m => zusagen.All(z => z.MitgliedId != m.Id))
            .Select(m => new Auswahleintrag(m.Id, Name(m.Id)))
            .OrderBy(e => e.Text, StringComparer.Create(new CultureInfo("de-DE"), ignoreCase: false)),
    ];

    /// "#31" statt einer stillen Luecke, wenn sich die Id nicht aufloesen laesst.
    private string Name(int mitgliedId) =>
        mitglieder.FirstOrDefault(m => m.Id == mitgliedId) is { } m
            ? $"{m.Vorname} {m.Nachname}" : $"#{mitgliedId}";

    /// Zusagen zuerst, Offene danach, Absagen ans Ende - innerhalb alphabetisch. Das ist
    /// die Reihenfolge, in der man beim Proben abhakt. Als Vorsortierung der `Items`, nicht
    /// als feste Sortierung: Die Tabelle laesst sich danach nach jeder Spalte umsortieren.
    private List<ZusageDto> Sortiert =>
    [
        .. zusagen
            .OrderBy(z => Rang(z.Status))
            .ThenBy(z => Name(z.MitgliedId), StringComparer.Create(new CultureInfo("de-DE"), ignoreCase: false)),
    ];

    private static int Rang(ZusageStatus status) => status switch
    {
        ZusageStatus.ZUGESAGT => 0,
        ZusageStatus.OFFEN => 1,
        _ => 2,
    };

    /// Abgesagte werden ZURUECKGENOMMEN - gedaempft und durchgestrichen -, nicht rot
    /// angestrichen; Zugesagte heben sich dezent gruen ab; Offene bleiben neutral und
    /// bekommen deshalb GAR KEINE Klasse. Die Farbe steht nie allein: Die Spalte "Zusage"
    /// nennt den Klartext, und der Ausdruck traegt ohnehin nur Text.
    ///
    /// Als Methodengruppe, nicht als Lambda im Markup - dieselbe Falle wie bei
    /// Tabelle.Kennung (CS8917).
    private static string? Zeilenklasse(ZusageDto zusage) => zusage.Status switch
    {
        ZusageStatus.ABGESAGT => "fs-zusage-abgesagt",
        ZusageStatus.ZUGESAGT => "fs-zusage-zugesagt",
        _ => null,
    };

    /// Fuenf Spalten statt der drei sichtbaren: Bei neuen Listen werden alle DTO-Felder als
    /// Zusatzspalten angeboten. `Uuid` ist dabei kein internes Feld - die Verwaltung braucht
    /// die Kennung, um den Antwort-Link von Hand herauszugeben. `Id` und `TerminId` haben
    /// keine Spalte: die eine ist die Kennung der Zeile, die andere fuer jede Zeile
    /// dieselbe (es ist die Liste EINES Termins).
    private List<Spalte<ZusageDto>> Spalten =>
    [
        // `Text` speist Suche, Sortierung und AUSDRUCK - im Ausdruck steht deshalb "Ja"/"Nein"
        // bzw. "Zugesagt", nicht das Bedienelement.
        new("Anwesend", z => Anwesende.Contains(z.MitgliedId) ? "Ja" : "Nein") { Inhalt = AnwesenheitsZelle },
        new("Name", z => Name(z.MitgliedId)),
        new("Zusage", z => Zusagedarstellung.Text(z.Status)) { Inhalt = StatusZelle },
        new("Mitgliedsnummer", z => Nummer(z.MitgliedId), StandardVerborgen: true),
        new("Antwort-Kennung", z => z.Uuid, StandardVerborgen: true),
        // KEINE Loeschspalte - der Knopf geht ueber `Tabelle.Zeilenaktionen` hinaus.
    ];

    /// Die Mitgliedsnummer statt der rohen `MitgliedId`: Dieselbe Auskunft ("welcher
    /// Datensatz ist das"), nur in der Form, die auf einem Ausdruck etwas bedeutet.
    /// Der Gedankenstrich fuer ein Mitglied ohne Nummer, "#id" fuer eines, das sich nicht
    /// aufloesen liess - dieselbe Unterscheidung wie in `Name`.
    private string Nummer(int mitgliedId) =>
        mitglieder.FirstOrDefault(m => m.Id == mitgliedId) is { } m
            ? m.Mitgliedsnummer ?? "–" : $"#{mitgliedId}";

    /// Die zuletzt geladene Termin-Id. **Zwei unabhaengige Schnitte gegen die
    /// Rueckkopplung mit der Elternkomponente**, weil dieser Reiter dem Elternteil
    /// zurueckruft:
    ///
    /// **Schnitt 1 (hier):** Geladen wird nur, wenn sich die Id wirklich geaendert hat -
    /// nicht bei jedem Parametersatz.
    ///
    /// **Schnitt 2 (siehe `Laden`):** `Geaendert` feuert NUR nach einer Benutzeraktion,
    /// nie nach dem Laden. Er spart einen nachweisbaren Umlauf; das haelt
    /// `Der_Zusagen_Reiter_kommt_nach_dem_Laden_zur_Ruhe` fest. Schnitt 1 ist in bUnit
    /// ohne messbare Wirkung und steht als Vorsorge - er macht diesen Teil unabhaengig
    /// davon, wie Blazor und MudBlazor die Parameter vergleichen.
    private int? zuletztGeladen;

    protected override async Task OnParametersSetAsync()
    {
        if (zuletztGeladen == TerminId) return;
        zuletztGeladen = TerminId;
        await Laden();
    }

    /// Laedt und meldet NICHTS. Wer die Elternkomponente benachrichtigen will, ruft
    /// `NeuLadenUndMelden` - und das tun ausschliesslich die Benutzeraktionen.
    private async Task Laden()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            // NEBENLAEUFIG: Keine der drei Abfragen haengt von einer anderen ab.
            //
            // DREI Fehlerregeln, je nachdem, was der Ausfall kostet:
            //
            // - Die ZUSAGEN sind die Hauptliste: Ohne sie gibt es hier nichts zu zeigen,
            //   ihr Ausfall geht in `fehler` und ersetzt die Liste.
            // - Die ANWESENHEIT laeuft ueber `Notfalls`: Ein fehlender Haken ist eine
            //   fehlende Auskunft, kein verlorener Weg.
            // - Das MITGLIEDERverzeichnis speist ein AUSWAHLFELD, und ein stillschweigend
            //   leeres Auswahlfeld sieht aus wie ein verlorener Wert. Der Ausfall wird
            //   deshalb gemeldet, und zwar AM FELD (siehe `mitgliederfehler`). Die Namen
            //   in der Liste fallen davon unberuehrt auf "#31" zurueck.
            var zusagenAufgabe = Api.TerminZusagen(TerminId);
            var mitgliederAufgabe = Ladehelfer.Fehlermeldung(async () => mitglieder = await Api.Mitglieder());
            var anwesendeAufgabe = Ladehelfer.Notfalls(Api.Anwesenheit(TerminId));

            await Task.WhenAll(zusagenAufgabe, mitgliederAufgabe, anwesendeAufgabe);

            zusagen = await zusagenAufgabe;
            mitgliederfehler = await mitgliederAufgabe;
            Anwesende = [.. await anwesendeAufgabe];
        });
        laeuft = false;
    }

    /// Nach einer Benutzeraktion: neu laden UND die Elternkomponente ihre Zaehler
    /// nachfuehren lassen. Der einzige Ort, an dem `Geaendert` feuert.
    private async Task NeuLadenUndMelden()
    {
        await Laden();
        await Geaendert.InvokeAsync();
    }

    private RenderFragment<ZusageDto> AnwesenheitsZelle => zusage => builder =>
    {
        builder.OpenComponent<MudCheckBox<bool>>(0);
        builder.AddAttribute(1, nameof(MudCheckBox<bool>.Value), Anwesende.Contains(zusage.MitgliedId));
        builder.AddAttribute(2, nameof(MudCheckBox<bool>.Dense), true);
        // Die Beschriftung nennt den Namen: In einer Spalte lauter gleicher Kaestchen waere
        // "Anwesend" allein fuer ein Vorleseprogramm nutzlos.
        builder.AddAttribute(3, nameof(MudCheckBox<bool>.UserAttributes),
            new Dictionary<string, object?> { ["aria-label"] = $"{Name(zusage.MitgliedId)} anwesend" });
        builder.AddAttribute(4, nameof(MudCheckBox<bool>.ValueChanged),
            EventCallback.Factory.Create<bool>(this, wert => AnwesenheitSetzen(zusage.MitgliedId, wert)));
        builder.CloseComponent();
    };

    private RenderFragment<ZusageDto> StatusZelle => zusage => builder =>
    {
        builder.OpenComponent<Auswahlfeld>(0);
        builder.AddAttribute(1, nameof(Auswahlfeld.Label), "Zusage");
        builder.AddAttribute(2, nameof(Auswahlfeld.Name), $"zusagestatus-{zusage.Id}");
        builder.AddAttribute(3, nameof(Auswahlfeld.Eintraege), Statuswerte);
        builder.AddAttribute(4, nameof(Auswahlfeld.Wert), (int?)zusage.Status);
        builder.AddAttribute(5, nameof(Auswahlfeld.WertChanged),
            EventCallback.Factory.Create<int?>(this, wert => StatusSetzen(zusage, wert)));
        builder.AddAttribute(6, nameof(Auswahlfeld.Pflicht), true);
        builder.CloseComponent();
    };

    private static IReadOnlyList<Auswahleintrag> Statuswerte =>
        [.. Zusagedarstellung.Alle.Select(s => new Auswahleintrag((int)s, Zusagedarstellung.Text(s)))];

    private RenderFragment<ZusageDto> LoeschZelle => zusage => builder =>
    {
        builder.OpenComponent<MudButton>(0);
        builder.AddAttribute(1, nameof(MudButton.Variant), Variant.Text);
        builder.AddAttribute(2, nameof(MudButton.Color), Color.Error);
        builder.AddAttribute(3, nameof(MudButton.OnClick),
            EventCallback.Factory.Create<MouseEventArgs>(this, () => Entfernen(zusage)));
        builder.AddAttribute(4, nameof(MudButton.ChildContent),
            (RenderFragment)(b => b.AddContent(0, "Entfernen")));
        builder.CloseComponent();
    };

    /// Optimistisch umschalten und bei einem Fehler zuruecknehmen.
    ///
    /// **`Task.Yield` ist nicht schmueckend, sondern traegt die Ruecknahme:**
    /// `StateHasChanged` stellt nur einen Rendervorgang in die
    /// Schlange. Antwortet der Server sofort - ein abgebrochener Verbindungsaufbau tut das -,
    /// laufen das optimistische Setzen und die Ruecknahme in DENSELBEN Rendervorgang, der
    /// Vergleich sieht "true vor, true nach" und laesst das Kaestchen so stehen, wie der
    /// Benutzer es geklickt hat - also falsch. `await Laden()` ist KEINE Alternative
    /// (ebenfalls gemessen).
    ///
    /// Meldet ausdruecklich NICHT an die Elternkomponente: Die Anwesenheit aendert weder
    /// die Zahl der Zusagen noch die der Offenen, und genau die zeigen Kopf und
    /// Reiterzaehler. Ein Rueckruf waere hier ein Umlauf ohne Wirkung.
    private async Task AnwesenheitSetzen(int mitgliedId, bool anwesend)
    {
        var vorher = new HashSet<int>(Anwesende);
        if (anwesend) Anwesende.Add(mitgliedId); else Anwesende.Remove(mitgliedId);
        StateHasChanged();
        await Task.Yield();
        try
        {
            await Api.AnwesenheitSetzen(TerminId, [.. Anwesende]);
        }
        catch (Exception)
        {
            Anwesende = vorher;
            StateHasChanged();
            Rueckmeldung.Fehler("Die Anwesenheit konnte nicht gespeichert werden.");
        }
    }

    /// Die Vereinigungsmenge, nicht die Ersetzung: Wer schon abgehakt ist, bleibt es - auch
    /// wenn er abgesagt hat und trotzdem gekommen ist.
    private async Task ZugesagteAbhaken()
    {
        var vorher = new HashSet<int>(Anwesende);
        foreach (var z in zusagen.Where(z => z.Status == ZusageStatus.ZUGESAGT)) Anwesende.Add(z.MitgliedId);
        StateHasChanged();
        await Task.Yield();
        try
        {
            await Api.AnwesenheitSetzen(TerminId, [.. Anwesende]);
        }
        catch (Exception)
        {
            Anwesende = vorher;
            StateHasChanged();
            Rueckmeldung.Fehler("Die Anwesenheit konnte nicht gespeichert werden.");
        }
    }

    /// Dieselbe Bauform wie `AnwesenheitSetzen` - siehe den Kommentar dort zu `Task.Yield`.
    /// Ohne optimistisches Setzen und Ruecknahme aendert sich im Fehlerzweig kein Zustand
    /// dieser Komponente, waehrend MudAutocomplete seinen inneren Text laengst auf die
    /// Auswahl des Benutzers gestellt hat: Die Zelle zeigte dauerhaft einen Stand, den der
    /// Server nicht hat.
    private async Task StatusSetzen(ZusageDto zusage, int? wert)
    {
        if (wert is not { } zahl || (ZusageStatus)zahl == zusage.Status) return;
        var vorher = zusage.Status;
        SetzeStatus(zusage.Id, (ZusageStatus)zahl);
        await Task.Yield();
        try
        {
            await Api.ZusageStatusSetzen(zusage.Id, (ZusageStatus)zahl);
            await NeuLadenUndMelden();
        }
        catch (Exception)
        {
            SetzeStatus(zusage.Id, vorher);
            Rueckmeldung.Fehler("Die Zusage konnte nicht gespeichert werden.");
        }
    }

    private void SetzeStatus(int zusageId, ZusageStatus status)
    {
        var stelle = zusagen.FindIndex(z => z.Id == zusageId);
        if (stelle >= 0) zusagen[stelle] = zusagen[stelle] with { Status = status };
        StateHasChanged();
    }

    private async Task Anfragen()
    {
        if (anfrageMitgliedId is not { } id) return;
        laeuftAktion = true;
        try
        {
            await Api.ZusageAnlegen(TerminId, id);
            anfrageMitgliedId = null;
            Rueckmeldung.Erfolg("Musiker angefragt.");
            await NeuLadenUndMelden();
        }
        catch (ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
        }
        catch (Exception)
        {
            Rueckmeldung.Fehler("Der Musiker konnte nicht angefragt werden.");
        }
        finally
        {
            laeuftAktion = false;
        }
    }

    /// Beide Zahlen nennen: Sonst saehen "nichts passiert" und "alle waren schon da" gleich
    /// aus.
    private async Task Erzeugen(bool nurSpielterminteilnehmer)
    {
        laeuftAktion = true;
        try
        {
            var ergebnis = await Api.ZusagenErzeugen(TerminId, nurSpielterminteilnehmer);
            Rueckmeldung.Erfolg(ergebnis.Angelegt == 0
                ? $"Keine neuen Zusagen — alle {ergebnis.BereitsVorhanden} waren bereits vorhanden."
                : $"{ergebnis.Angelegt} Zusagen angelegt, {ergebnis.BereitsVorhanden} waren bereits vorhanden.");
            await NeuLadenUndMelden();
        }
        catch (ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
        }
        catch (Exception)
        {
            Rueckmeldung.Fehler("Die Zusagen konnten nicht erzeugt werden.");
        }
        finally
        {
            laeuftAktion = false;
        }
    }

    private async Task Erinnern()
    {
        laeuftAktion = true;
        erinnert = true;
        try
        {
            var ergebnis = await Api.ErinnereTermin(TerminId);
            Rueckmeldung.Erfolg(ergebnis.Zusagen.Mitglieder == 0
                ? "Keine Erinnerung nötig — es sind keine Zusagen fällig offen."
                : $"{ergebnis.Zusagen.Mitglieder} Mitglieder an ihre offene Zusage erinnert.");
        }
        catch (ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
        }
        catch (Exception)
        {
            Rueckmeldung.Fehler("Die Erinnerung konnte nicht verschickt werden.");
        }
        finally
        {
            laeuftAktion = false;
            erinnert = false;
        }
    }

    private Task Entfernen(ZusageDto zusage)
    {
        var parameter = new DialogParameters<RueckfrageDialog>
        {
            { x => x.Frage, $"Soll die Anfrage an {Name(zusage.MitgliedId)} wirklich zurückgenommen werden?" },
            { x => x.Tun, () => Api.ZusageLoeschen(zusage.Id) },
            { x => x.ErfolgsMeldung, "Anfrage zurückgenommen." },
            { x => x.KnopfText, "Zurücknehmen" },
        };
        return DialogService.ZeigenUndNeuLaden("Anfrage zurücknehmen", parameter, NeuLadenUndMelden);
    }

    /// Die Rueckfrage nennt die Zahl UND was verlorengeht - "Alle entfernen" an einem Termin
    /// mit hundert Antworten ist die teuerste Handlung dieser Seite.
    private Task AlleEntfernen()
    {
        var anzahl = zusagen.Count;
        var parameter = new DialogParameters<RueckfrageDialog>
        {
            { x => x.Frage, $"Sollen wirklich alle {anzahl} Zusagen dieses Termins entfernt werden? " +
                            "Bereits gegebene Antworten gehen dabei verloren." },
            { x => x.Tun, async () =>
                {
                    var geloescht = await Api.AlleZusagenLoeschen(TerminId);
                    Rueckmeldung.Erfolg($"{geloescht} Zusagen entfernt.");
                } },
            // Der RueckfrageDialog meldet den Erfolg selbst; die Zahl kennt er nicht, also
            // meldet `Tun` sie oben. Damit nicht zwei Meldungen erscheinen, traegt diese
            // hier den leeren Text: `Rueckmeldung.Erfolg("")` zeigt keine Snackbar.
            { x => x.ErfolgsMeldung, "" },
            { x => x.KnopfText, "Alle entfernen" },
        };
        return DialogService.ZeigenUndNeuLaden("Alle Zusagen entfernen", parameter, NeuLadenUndMelden);
    }
}
