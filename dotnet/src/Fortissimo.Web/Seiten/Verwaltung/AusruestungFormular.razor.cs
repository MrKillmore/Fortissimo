using Fortissimo.Shared.Ausruestungsgegenstaende;
using Fortissimo.Shared.Json;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class AusruestungFormular
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    /// `null` heisst anlegen.
    [Parameter] public AusruestungsgegenstandDto? Stueck { get; set; }

    [Parameter, EditorRequired] public IReadOnlyList<Auswahleintrag> Typen { get; set; } = [];
    [Parameter, EditorRequired] public IReadOnlyList<Auswahleintrag> Instrumententypen { get; set; } = [];
    [Parameter, EditorRequired] public IReadOnlyList<Auswahleintrag> Mitglieder { get; set; } = [];

    private int? ausruestungstypId;
    private int? instrumententypId;
    private string auspraegung = "";
    private string inventarnummer = "";
    private DateTime? anschaffungsdatum;
    private string anschaffungspreisEuro = "";
    private int? ausgegebenAnMitgliedId;
    private DateTime? ausgabedatum;
    private bool ausgemustert;
    private string? fehler;

    /// Von hier zum Mitglied springen, ohne das angefangene Formular zu verlieren.
    /// Methodengruppe statt Lambda im Razor - ein Lambda dort waere CS8917 (kein Zieltyp).
    private static string ZumMitglied(int id) => $"/mitglieder/{id}/bearbeiten";

    protected override void OnInitialized()
    {
        if (Stueck is null) return;
        ausruestungstypId = Stueck.AusruestungstypId;
        instrumententypId = Stueck.InstrumententypId;
        auspraegung = Stueck.Auspraegung ?? "";
        inventarnummer = Stueck.Inventarnummer ?? "";
        anschaffungsdatum = Stueck.Anschaffungsdatum;
        anschaffungspreisEuro = Geldbetrag.AlsEingabe(Stueck.AnschaffungspreisCent);
        ausgegebenAnMitgliedId = Stueck.AusgegebenAnMitgliedId;
        ausgabedatum = Stueck.Ausgabedatum;
        ausgemustert = Stueck.Ausgemustert;
    }

    /// Ein Ausruestungsgegenstand hat keinen eigenen Namen. Den Typnamen liefert die
    /// bereits uebergebene Auswahlliste; ein zweiter Weg dorthin entsteht nicht.
    private string Bezeichnung(AusruestungsgegenstandDto stueck) =>
        $"{Typen.FirstOrDefault(t => t.Id == stueck.AusruestungstypId)?.Text ?? "Gegenstand"} {stueck.Inventarnummer ?? ""}".Trim();

    /// Ein Kalenderdatum gehoert als UTC-Mitternacht in die Datenbank (ZeitstempelKonvention).
    /// MudDatePicker liefert einen lokalen DateTime - ohne SpecifyKind auf den Tagesanteil
    /// wanderte das Datum je nach Zeitzone einen Tag zurueck.
    private static DateTime? AlsKalendertag(DateTime? datum) =>
        datum is null ? null : DateTime.SpecifyKind(datum.Value.Date, DateTimeKind.Utc);

    private async Task<bool> Speichern()
    {
        fehler = null;
        if (ausruestungstypId is null)
        {
            fehler = "Bitte einen Ausrüstungstyp auswählen.";
            return false;
        }

        // VersucheCent steht in Fortissimo.Web.Common.Geldbetrag, nicht hier -
        // TerminartDialog braucht denselben Umrechnungsschritt.
        if (!Geldbetrag.VersucheCent(anschaffungspreisEuro, out var cent))
        {
            fehler = "Der Anschaffungspreis muss eine Zahl ohne Vorzeichen sein, zum Beispiel 120,00.";
            return false;
        }

        try
        {
            if (Stueck is null)
            {
                var neu = await Api.AusruestungsgegenstandAnlegen(new CreateAusruestungsgegenstandDto
                {
                    AusruestungstypId = ausruestungstypId,
                    InstrumententypId = instrumententypId,
                    Auspraegung = FeldEingabe.Leer(auspraegung),
                    Inventarnummer = FeldEingabe.Leer(inventarnummer),
                    Anschaffungsdatum = AlsKalendertag(anschaffungsdatum),
                    AnschaffungspreisCent = cent,
                    AusgegebenAnMitgliedId = ausgegebenAnMitgliedId,
                    Ausgabedatum = AlsKalendertag(ausgabedatum),
                });
                Rueckmeldung.Erfolg("Ausrüstungsgegenstand angelegt.");
                // Nach dem Anlegen auf den neuen Datensatz, nicht zurueck in die Liste
                // (Nutzer am 2026-09-19). Dort steht, was als Naechstes zu tun ist - und
                // wer auf der Neu-Seite bliebe, legte beim zweiten Klick ein zweites an.
                Navigation.NavigateTo($"/ausruestungsgegenstaende/{neu.Id}/bearbeiten");
            }
            else
            {
                await Api.AusruestungsgegenstandAendern(Stueck.Id, Aenderungen(Stueck, cent));
                Rueckmeldung.Erfolg("Ausrüstungsgegenstand gespeichert.");
            }

            return true;
        }
        catch (ApiFehler e)
        {
            fehler = e.Message;
            return false;
        }
    }

    private UpdateAusruestungsgegenstandDto Aenderungen(AusruestungsgegenstandDto alt, int? cent)
    {
        var anschaffung = AlsKalendertag(anschaffungsdatum);
        var ausgabe = AlsKalendertag(ausgabedatum);
        return new UpdateAusruestungsgegenstandDto
        {
            AusruestungstypId = ausruestungstypId == alt.AusruestungstypId
                ? Feld<int?>.Leer : Feld<int?>.Mit(ausruestungstypId),
            InstrumententypId = instrumententypId == alt.InstrumententypId
                ? Feld<int?>.Leer : Feld<int?>.Mit(instrumententypId),
            Auspraegung = FeldEingabe.Geaendert(auspraegung, alt.Auspraegung),
            Inventarnummer = FeldEingabe.Geaendert(inventarnummer, alt.Inventarnummer),
            Anschaffungsdatum = anschaffung == alt.Anschaffungsdatum
                ? Feld<DateTime?>.Leer : Feld<DateTime?>.Mit(anschaffung),
            AnschaffungspreisCent = cent == alt.AnschaffungspreisCent
                ? Feld<int?>.Leer : Feld<int?>.Mit(cent),
            AusgegebenAnMitgliedId = ausgegebenAnMitgliedId == alt.AusgegebenAnMitgliedId
                ? Feld<int?>.Leer : Feld<int?>.Mit(ausgegebenAnMitgliedId),
            Ausgabedatum = ausgabe == alt.Ausgabedatum
                ? Feld<DateTime?>.Leer : Feld<DateTime?>.Mit(ausgabe),
            Ausgemustert = ausgemustert == alt.Ausgemustert
                ? Feld<bool?>.Leer : Feld<bool?>.Mit(ausgemustert),
        };
    }
}
