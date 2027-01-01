using Fortissimo.Shared.Instrumententypen;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

/// Anlegen und Aendern auf einer eigenen Seite - `Typ == null` heisst anlegen. Der Unterschied
/// steckt allein im DTO: POST schickt alle Pflichtfelder, PATCH nur das, was der Benutzer
/// angefasst hat (Feld&lt;T&gt;).
public partial class InstrumententypFormular
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    /// `null` heisst anlegen.
    [Parameter] public InstrumententypDto? Typ { get; set; }

    [Parameter, EditorRequired] public IReadOnlyList<StammdatenWertDto> Vortragsarten { get; set; } = [];

    private string wert = "";
    private int? sortierung;
    private bool aktiv = true;
    private readonly HashSet<int> gewaehlt = [];
    private string? fehler;

    protected override void OnInitialized()
    {
        if (Typ is null) return;
        wert = Typ.Wert;
        sortierung = Typ.Sortierung;
        aktiv = Typ.Aktiv;
        foreach (var zeile in Typ.Vortragsarten) gewaehlt.Add(zeile.VortragsartId);
    }

    private void Umschalten(int vortragsartId)
    {
        if (!gewaehlt.Remove(vortragsartId)) gewaehlt.Add(vortragsartId);
    }

    /// Einziger Speicherpfad - FormularDialog ruft ihn beim Klick auf "Speichern" und beim
    /// Absenden per Eingabetaste auf, mit gemeinsamer Sperre. `false` haelt den Dialog offen,
    /// damit nichts Eingegebenes verloren geht.
    ///
    /// Nur `ApiFehler` gefangen, wie KontaktdatenDialog.Speichern es vormacht: Ladehelfer ist
    /// fuer das Laden gedacht; ein Netzwerkfehler beim Speichern soll sichtbar bleiben statt
    /// als "gespeichert" durchzugehen.
    private async Task<bool> Speichern()
    {
        fehler = null;
        if (string.IsNullOrWhiteSpace(wert))
        {
            fehler = "Name ist erforderlich.";
            return false;
        }

        // Der Server verlangt mindestens eine Vortragsart (CreateInstrumententypDto.
        // VortragsartIds ist [Required]) - hier gemeldet statt als 400 zurueckzukommen.
        if (gewaehlt.Count == 0)
        {
            fehler = "Bitte mindestens eine Vortragsart auswählen.";
            return false;
        }

        try
        {
            if (Typ is null)
            {
                var neu = await Api.InstrumententypAnlegen(new CreateInstrumententypDto
                {
                    Wert = wert,
                    Sortierung = sortierung,
                    VortragsartIds = [.. gewaehlt],
                });
                Rueckmeldung.Erfolg("Instrumententyp angelegt.");
                // Nach dem Anlegen auf den neuen Datensatz, nicht zurueck in die Liste
                // (Nutzer am 2026-09-19). Dort steht, was als Naechstes zu tun ist - und
                // wer auf der Neu-Seite bliebe, legte beim zweiten Klick ein zweites an.
                Navigation.NavigateTo($"/instrumententypen/{neu.Id}/bearbeiten");
            }
            else
            {
                await Api.InstrumententypAendern(Typ.Id, Aenderungen(Typ));
                Rueckmeldung.Erfolg("Instrumententyp gespeichert.");
            }

            return true;
        }
        catch (ApiFehler e)
        {
            fehler = e.Message;
            return false;
        }
    }

    /// Nur was der Benutzer angefasst hat, geht hinaus - dafuer gibt es Feld&lt;T&gt;: "fehlt"
    /// heisst "nicht aendern". Die Eignung geht als flache Id-Liste hinaus, nicht als die
    /// gelesenen VortragsartZeileDto: Eine GET-Antwort darf nie unveraendert in ein PATCH
    /// zurueck (Merker nested-response-roundtrip-validation-bug).
    private UpdateInstrumententypDto Aenderungen(InstrumententypDto alt) => new()
    {
        Wert = wert.Trim() == alt.Wert ? Feld<string>.Leer : Feld<string>.Mit(wert.Trim()),
        Sortierung = sortierung == alt.Sortierung ? Feld<int?>.Leer : Feld<int?>.Mit(sortierung),
        Aktiv = aktiv == alt.Aktiv ? Feld<bool?>.Leer : Feld<bool?>.Mit(aktiv),
        VortragsartIds = gewaehlt.SetEquals(alt.Vortragsarten.Select(z => z.VortragsartId))
            ? Feld<List<int>>.Leer
            : Feld<List<int>>.Mit([.. gewaehlt]),
    };
}
