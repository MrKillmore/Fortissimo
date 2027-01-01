using Fortissimo.Shared.Instrumententypen;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Terminarten;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class TerminartFormular
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    /// `null` heisst anlegen.
    [Parameter] public TerminartDto? Art { get; set; }

    [Parameter, EditorRequired] public IReadOnlyList<InstrumententypDto> Instrumententypen { get; set; } = [];

    /// Die Stammdaten-Kategorie "vortragsarten". Auch die abgeschalteten Werte, damit eine
    /// bereits gesetzte Vortragsart nicht aus dem Feld faellt - `Auswahleintrag.Aus` siebt
    /// die uebrigen inaktiven aus.
    [Parameter, EditorRequired] public IReadOnlyList<StammdatenWertDto> Vortragsarten { get; set; } = [];

    private string wert = "";
    private string preisEuro = "";
    private bool aktiv = true;
    private bool fuerStatistik = true;
    private int? vortragsartId;
    private readonly List<MindestbesetzungSchreibDto> zeilen = [];
    private int? neuerTyp;
    private int neueStimme = 1;
    private int neueAnzahl = 1;
    private string? fehler;

    /// Nur aktive Typen lassen sich neu zuordnen; ein bereits zugeordneter inaktiver Typ
    /// bleibt in der Liste stehen und wird ueber InstrumententypText weiterhin benannt.
    private IReadOnlyList<Auswahleintrag> AktiveTypen =>
        [.. Instrumententypen.Where(t => t.Aktiv).Select(t => new Auswahleintrag(t.Id, t.Wert, t.Sortierung))];

    /// Aktive Vortragsarten plus die aktuell gesetzte - dieselbe Regel wie ueberall bei
    /// abschaltbaren Nachschlagewerten.
    private IReadOnlyList<Auswahleintrag> AuswahlVortragsarten =>
        Auswahleintrag.Aus(Vortragsarten, Art?.VortragsartId, v => v.Id, v => v.Aktiv, v => v.Wert, v => v.Sortierung);

    private string InstrumententypText(int id) =>
        Instrumententypen.FirstOrDefault(t => t.Id == id)?.Wert ?? $"#{id}";

    protected override void OnInitialized()
    {
        if (Art is null) return;
        wert = Art.Wert;
        preisEuro = Geldbetrag.AlsEingabe(Art.PreisvorschlagCent);
        aktiv = Art.Aktiv;
        fuerStatistik = Art.FuerStatistik;
        vortragsartId = Art.VortragsartId;
        // Die Lese-Zeile traegt Id und TerminartId, die Schreib-Zeile nicht - hier wird
        // umgefuellt, nicht durchgereicht.
        zeilen.AddRange(Art.Mindestbesetzung.Select(z => new MindestbesetzungSchreibDto
        {
            InstrumententypId = z.InstrumententypId,
            Stimme = z.Stimme,
            Anzahl = z.Anzahl,
        }));
    }

    private void ZeileHinzufuegen()
    {
        if (neuerTyp is not { } typ || neueStimme < 1 || neueAnzahl < 1) return;
        zeilen.Add(new MindestbesetzungSchreibDto { InstrumententypId = typ, Stimme = neueStimme, Anzahl = neueAnzahl });
        neuerTyp = null;
        neueStimme = 1;
        neueAnzahl = 1;
    }

    private async Task<bool> Speichern()
    {
        fehler = null;
        if (string.IsNullOrWhiteSpace(wert))
        {
            fehler = "Name ist erforderlich.";
            return false;
        }

        if (!Geldbetrag.VersucheCent(preisEuro, out var cent))
        {
            fehler = "Der Preisvorschlag muss eine Zahl ohne Vorzeichen sein, zum Beispiel 250,00.";
            return false;
        }

        try
        {
            if (Art is null)
            {
                var neu = await Api.TerminartAnlegen(new CreateTerminartDto
                {
                    Wert = wert,
                    PreisvorschlagCent = cent,
                    FuerStatistik = fuerStatistik,
                    VortragsartId = vortragsartId,
                    Mindestbesetzung = [.. zeilen],
                });
                Rueckmeldung.Erfolg("Terminart angelegt.");
                // Nach dem Anlegen auf den neuen Datensatz, nicht zurueck in die Liste
                // (Nutzer am 2026-09-19). Dort steht, was als Naechstes zu tun ist - und
                // wer auf der Neu-Seite bliebe, legte beim zweiten Klick ein zweites an.
                Navigation.NavigateTo($"/terminarten/{neu.Id}/bearbeiten");
            }
            else
            {
                await Api.TerminartAendern(Art.Id, Aenderungen(Art, cent));
                Rueckmeldung.Erfolg("Terminart gespeichert.");
            }

            return true;
        }
        catch (ApiFehler e)
        {
            fehler = e.Message;
            return false;
        }
    }

    private UpdateTerminartDto Aenderungen(TerminartDto alt, int? cent) => new()
    {
        Wert = wert.Trim() == alt.Wert ? Feld<string>.Leer : Feld<string>.Mit(wert.Trim()),
        PreisvorschlagCent = cent == alt.PreisvorschlagCent ? Feld<int?>.Leer : Feld<int?>.Mit(cent),
        Aktiv = aktiv == alt.Aktiv ? Feld<bool?>.Leer : Feld<bool?>.Mit(aktiv),
        FuerStatistik = fuerStatistik == alt.FuerStatistik ? Feld<bool?>.Leer : Feld<bool?>.Mit(fuerStatistik),
        // Auch das Leeren geht mit: `Feld<int?>.Mit(null)` ist gesetzt und traegt null - der
        // Server loescht die Zuordnung dann ausdruecklich.
        VortragsartId = vortragsartId == alt.VortragsartId ? Feld<int?>.Leer : Feld<int?>.Mit(vortragsartId),
        // Links steht die Eigenschaft `UpdateTerminartDto.Mindestbesetzung`, rechts die
        // Klasse `Fortissimo.Web.Common.Mindestbesetzung`: Ein Objektinitialisierer loest
        // den Namen links ueber den Zieltyp auf, rechts ueber den gewoehnlichen
        // Geltungsbereich.
        Mindestbesetzung = Mindestbesetzung.Gleich(zeilen, alt.Mindestbesetzung)
            ? Feld<List<MindestbesetzungSchreibDto>>.Leer
            : Feld<List<MindestbesetzungSchreibDto>>.Mit([.. zeilen]),
    };

}
