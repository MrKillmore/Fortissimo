using Fortissimo.Shared;
using Fortissimo.Shared.Einzelproben;
using Fortissimo.Shared.Json;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class EinzelprobeFormular
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    [Parameter, EditorRequired] public EinzelprobeDto Probe { get; set; } = null!;

    private bool faelltAus;
    private string probenort = "";
    private string sonderausruestung = "";
    private string probenplan = "";
    private string? fehler;

    /// Derselbe Waechter wie in `TerminFormular`: `OnParametersSet` laeuft bei jeder
    /// Parameterzuweisung, und ein Vorbelegen je Rendervorgang ueberschriebe, was der
    /// Benutzer gerade tippt.
    private int vorbelegtFuer;

    protected override void OnParametersSet()
    {
        if (Probe.Id == vorbelegtFuer) return;
        vorbelegtFuer = Probe.Id;
        faelltAus = Probe.Status == EinzelprobeStatus.AUSGEFALLEN;
        probenort = Probe.AbweichenderProbenort ?? "";
        sonderausruestung = Probe.SonderausruestungsHinweis ?? "";
        probenplan = Probe.Probenplan ?? "";
    }

    /// Nur GEAENDERTE Felder gehen ins PATCH. `FeldEingabe.Geaendert` liefert
    /// `Feld&lt;string&gt;.Leer`, wenn sich nichts geaendert hat, und `Feld&lt;string&gt;.Mit(null)`
    /// fuer ein geleertes Feld - ein geleerter Probenort soll auch geloescht bleiben.
    ///
    /// Der Status geht nur hinaus, wenn der Haken sich geaendert hat: `UpdateEinzelprobeDto
    /// .Status` traegt `[FeldPflicht]` und darf nicht auf null gesetzt werden.
    ///
    /// `Datum` geht NIE hinaus: Das Formular bietet es nicht an, `Feld&lt;DateTime?&gt;.Leer`
    /// heisst "unangetastet".
    private async Task<bool> Speichern()
    {
        fehler = null;
        var neuerStatus = faelltAus ? EinzelprobeStatus.AUSGEFALLEN : EinzelprobeStatus.STATTFINDEND;
        var dto = new UpdateEinzelprobeDto
        {
            Status = neuerStatus == Probe.Status
                ? Feld<EinzelprobeStatus?>.Leer
                : Feld<EinzelprobeStatus?>.Mit(neuerStatus),
            AbweichenderProbenort = FeldEingabe.Geaendert(probenort, Probe.AbweichenderProbenort),
            SonderausruestungsHinweis = FeldEingabe.Geaendert(sonderausruestung, Probe.SonderausruestungsHinweis),
            Probenplan = FeldEingabe.Geaendert(probenplan, Probe.Probenplan),
        };
        try
        {
            await Api.EinzelprobeAendern(Probe.Id, dto);
            Rueckmeldung.Erfolg("Einzelprobe gespeichert.");
            // **KEINE Navigation.** Ein Aenderungs-Speichern laesst den Benutzer stehen,
            // wo er ist - so halten es seit v3.1.55 alle achtzehn Formulare, nur das
            // Anlegen fuehrt weiter (auf den neu angelegten Datensatz).
            //
            // Hier stand bis v4.0.5 `Navigation.NavigateTo("")`. Ein LEERES Ziel ist die
            // Wurzel, und die leitet auf /mein/termine um (`Seiten/Start.razor`) - wer eine
            // Einzelprobe speicherte, landete im Mitgliederbereich (Nutzer am 2026-09-20).
            // Entstanden ist die Zeile am 2026-09-15 als zweiter, ueberzaehliger Aufruf
            // neben dem richtigen; beim Umbau "Speichern bleibt stehen" wurde dann der
            // richtige entfernt und dieser blieb liegen.
            return true;
        }
        catch (ApiFehler e)
        {
            fehler = e.Message;
            return false;
        }
        catch (Exception)
        {
            fehler = "Die Einzelprobe konnte nicht gespeichert werden.";
            return false;
        }
    }

}
