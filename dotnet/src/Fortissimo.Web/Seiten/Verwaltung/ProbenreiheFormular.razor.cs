using Fortissimo.Shared.Json;
using Fortissimo.Shared.Probenreihen;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class ProbenreiheFormular
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    /// `null` heisst anlegen.
    [Parameter] public ProbenreiheDto? Reihe { get; set; }

    private string wert = "";
    private int? wochentag;
    private string startzeit = "";
    private string endzeit = "";
    private string probenort = "";
    private int? sortierung;
    private bool aktiv = true;
    private string? fehler;

    protected override void OnInitialized()
    {
        if (Reihe is null) return;
        wert = Reihe.Wert;
        wochentag = Reihe.Wochentag;
        startzeit = Reihe.Startzeit ?? "";
        endzeit = Reihe.Endzeit ?? "";
        probenort = Reihe.Probenort ?? "";
        sortierung = Reihe.Sortierung;
        aktiv = Reihe.Aktiv;
    }

    private async Task<bool> Speichern()
    {
        fehler = null;
        if (string.IsNullOrWhiteSpace(wert))
        {
            fehler = "Name ist erforderlich.";
            return false;
        }

        try
        {
            if (Reihe is null)
            {
                var neu = await Api.ProbenreiheAnlegen(new CreateProbenreiheDto
                {
                    Wert = wert,
                    Wochentag = wochentag,
                    Startzeit = FeldEingabe.Leer(startzeit),
                    Endzeit = FeldEingabe.Leer(endzeit),
                    Probenort = FeldEingabe.Leer(probenort),
                    Sortierung = sortierung,
                });
                Rueckmeldung.Erfolg("Probenreihe angelegt.");
                // Nach dem Anlegen auf den neuen Datensatz, nicht zurueck in die Liste
                // (Nutzer am 2026-09-19). Dort steht, was als Naechstes zu tun ist - und
                // wer auf der Neu-Seite bliebe, legte beim zweiten Klick ein zweites an.
                Navigation.NavigateTo($"/probenreihen/{neu.Id}");
            }
            else
            {
                await Api.ProbenreiheAendern(Reihe.Id, Aenderungen(Reihe));
                Rueckmeldung.Erfolg("Probenreihe gespeichert.");
            }

            return true;
        }
        catch (ApiFehler e)
        {
            fehler = e.Message;
            return false;
        }
    }

    /// Leeres Eingabefeld heisst "loeschen", nicht "unveraendert" - alle vier Textspalten sind
    /// in Prisma nullbar, ein ausdrueckliches null loescht sie also zu Recht (siehe
    /// ProbenreihenRepository.Update). `FeldEingabe.Geaendert` (Fortissimo.Web.Common) trimmt
    /// dabei auch den alten Wert, bevor verglichen wird: Ein Altdatensatz mit
    /// Randleerzeichen (nach der Altdaten-Uebernahme real moeglich) wiche sonst vom
    /// getrimmten neuen Wert ab, obwohl niemand das Feld angefasst hat.
    private UpdateProbenreiheDto Aenderungen(ProbenreiheDto alt) => new()
    {
        Wert = wert.Trim() == alt.Wert ? Feld<string>.Leer : Feld<string>.Mit(wert.Trim()),
        Wochentag = wochentag == alt.Wochentag ? Feld<int?>.Leer : Feld<int?>.Mit(wochentag),
        Startzeit = FeldEingabe.Geaendert(startzeit, alt.Startzeit),
        Endzeit = FeldEingabe.Geaendert(endzeit, alt.Endzeit),
        Probenort = FeldEingabe.Geaendert(probenort, alt.Probenort),
        Sortierung = sortierung == alt.Sortierung ? Feld<int?>.Leer : Feld<int?>.Mit(sortierung),
        Aktiv = aktiv == alt.Aktiv ? Feld<bool?>.Leer : Feld<bool?>.Mit(aktiv),
    };

}
