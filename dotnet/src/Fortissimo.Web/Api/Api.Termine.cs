using System.Net.Http.Json;
using System.Net;
using Fortissimo.Shared.Termine;
using Fortissimo.Shared.Zusagen;
using Fortissimo.Shared;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Api;

/// Termine - Teil von `Api`, siehe ApiClient.cs.
public sealed partial class Api
{
    /// Die Agenda EINES Jahres. `GET termine?jahr=` liefert `TerminMitZusagenDto` -
    /// dieselben Felder wie `TerminDto` plus den Zusagestand -, aufsteigend nach Datum.
    /// Ohne den Parameter kaemen nach der Altdaten-Uebernahme ueber tausend Termine ueber
    /// die Leitung (siehe den Kommentar an TermineController.FindAll).
    public Task<List<TerminMitZusagenDto>> TermineImJahr(int jahr) =>
        Hole<List<TerminMitZusagenDto>>($"termine?jahr={jahr}");

    /// ALLE Termine - und zwar in einer ANDEREN Form: `GET termine` ohne `jahr` liefert
    /// `TerminMitVorgaengenDto` mit dem Stand von Spielauftrag und Rechnung, absteigend
    /// nach Datum. Zwei Antworttypen also, weshalb die Listenseite zwei Listen haelt.
    public Task<List<TerminMitVorgaengenDto>> Termine() => Hole<List<TerminMitVorgaengenDto>>("termine");

    /// Die Jahre mit Terminen, juengstes zuerst. Das laufende Jahr ist immer dabei, auch
    /// wenn es noch leer ist (TermineService.GetJahre) - die Auswahlbox soll darauf
    /// vorbelegt starten koennen.
    public Task<List<int>> TerminJahre() => Hole<List<int>>("termine/jahre");

    public Task<TerminDto> Termin(int id) => Hole<TerminDto>($"termine/{id}");

    /// Laesst `CreateTerminDto.Mindestbesetzung` und `PreisCent` weg, uebernimmt der Server
    /// beide von der Terminart (TermineService.Create). Eine LEERE Liste ist dagegen
    /// ausdruecklich "keine Mindestbesetzung" - deshalb schickt /termine/neu weder das eine
    /// noch das andere.
    public Task<TerminDto> TerminAnlegen(CreateTerminDto dto) => Poste<TerminDto>("termine", dto);

    /// Legt denselben Termin ein Jahr spaeter noch einmal an - als Vorschlag. **Ohne
    /// Rumpf**: Was uebernommen wird, entscheidet der Server; `Poste` verlangt eines,
    /// deshalb ein leeres Objekt. Zurueck kommt der neue Termin, damit die Seite ihn
    /// gleich oeffnen kann.
    public Task<TerminDto> TerminKopieren(int id) => Poste<TerminDto>($"termine/{id}/kopie", new { });

    /// Die Zusagen EINES Termins - der Gegenpart zu `MitgliedZusagen`, dieselbe Liste aus
    /// der anderen Richtung. Die Terminseite holt sie schon beim Oeffnen, damit Kopfmarke
    /// und Reiterzaehler den Zusagestand nennen koennen, ohne dass man erst hineinklicken
    /// muss.
    /// Soll und Ist der Besetzung eines Termins - je Instrumententyp und Stimme drei Zahlen
    /// aus den Zusagen, dazu die Mindestanzahl als Referenz. Die Zahlen rechnet der Server:
    /// Sie haengen an der Vortragsart der Terminart und an den Instrumentenzuordnungen aller
    /// Mitglieder, die hier gar nicht vorliegen.
    public Task<TerminBesetzungDto> TerminBesetzung(int terminId) =>
        Hole<TerminBesetzungDto>($"termine/{terminId}/besetzung");

    public Task<List<ZusageDto>> TerminZusagen(int terminId) =>
        Hole<List<ZusageDto>>($"termine/{terminId}/zusagen");

    /// Ob der Termin gelöscht werden darf und was dabei mit verschwindet - die Grundlage der
    /// Rückfrage. Der Server rechnet das, denn Sperrgrund (Rechnung, abgeschlossen) und
    /// Dateizählung hängen an Daten, die hier nicht vorliegen.
    public Task<TerminLoeschVorschauDto> TerminLoeschvorschau(int terminId) =>
        Hole<TerminLoeschVorschauDto>($"termine/{terminId}/loeschvorschau");

    /// Löscht den Termin samt abhängigen Daten. Der Server antwortet mit 409 und einem
    /// Satz, wenn eine Rechnung daran hängt oder er abgeschlossen ist.
    public Task TerminLoeschen(int terminId) => Entferne($"termine/{terminId}");

    /// Zeigt, was die Vorabbenachrichtigung enthält und wen sie erreicht, ohne zu senden.
    public Task<VorabbenachrichtigungVorschauDto> VorabbenachrichtigungVorschau(int terminId, string? vortext) =>
        Poste<VorabbenachrichtigungVorschauDto>($"termine/{terminId}/vorabbenachrichtigung/vorschau",
            new VorabbenachrichtigungDto { Vortext = vortext });

    /// Schickt die Vorabbenachrichtigung an alle Mitglieder mit einer Zusage an diesem Termin.
    public Task<VorabbenachrichtigungErgebnisDto> VorabbenachrichtigungSenden(int terminId, string? vortext) =>
        Poste<VorabbenachrichtigungErgebnisDto>($"termine/{terminId}/vorabbenachrichtigung",
            new VorabbenachrichtigungDto { Vortext = vortext });
}
