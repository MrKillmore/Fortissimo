using Fortissimo.Shared.Json;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class StammdatenWertFormular
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    /// `null` heisst anlegen.
    [Parameter] public StammdatenWertDto? Wert { get; set; }

    /// Der Schluessel der Kategorie, in die ein neuer Wert gehoert. Auch beim Aendern
    /// gesetzt, obwohl der PATCH ihn nicht braucht - ein Parameter, der je nach Fall fehlt,
    /// waere schwerer zu lesen als einer, der manchmal ungenutzt bleibt.
    [Parameter, EditorRequired] public string KategorieKey { get; set; } = null!;

    private string text = "";
    private int? sortierung;
    private bool aktiv = true;
    private string? fehler;

    protected override void OnInitialized()
    {
        if (Wert is null) return;
        text = Wert.Wert;
        sortierung = Wert.Sortierung;
        aktiv = Wert.Aktiv;
    }

    private async Task<bool> Speichern()
    {
        fehler = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            fehler = "Wert ist erforderlich.";
            return false;
        }

        try
        {
            if (Wert is null)
            {
                await Api.StammdatenWertAnlegen(KategorieKey,
                    new CreateWertDto { Wert = text.Trim(), Sortierung = sortierung });
                Rueckmeldung.Erfolg("Wert angelegt.");
                Navigation.NavigateTo($"/stammdaten?kategorie={KategorieKey}");
            }
            else
            {
                await Api.StammdatenWertAendern(Wert.Id, new UpdateWertDto
                {
                    Wert = text.Trim() == Wert.Wert ? Feld<string>.Leer : Feld<string>.Mit(text.Trim()),
                    Sortierung = sortierung == Wert.Sortierung ? Feld<int?>.Leer : Feld<int?>.Mit(sortierung),
                    Aktiv = aktiv == Wert.Aktiv ? Feld<bool?>.Leer : Feld<bool?>.Mit(aktiv),
                });
                Rueckmeldung.Erfolg("Wert gespeichert.");
            }

            return true;
        }
        catch (ApiFehler e)
        {
            fehler = e.Message;
            return false;
        }
    }
}
