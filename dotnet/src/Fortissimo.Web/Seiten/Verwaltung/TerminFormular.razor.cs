using Fortissimo.Shared;
using Fortissimo.Shared.Instrumententypen;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Kunden;
using Fortissimo.Shared.Terminarten;
using Fortissimo.Shared.Termine;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class TerminFormular
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    /// Anders als `KundeFormular` NICHT nullbar: Einen Termin legt man auf `/termine/neu`
    /// an, und dort steht ein eigenes, dreifeldriges Formular. Ein gemeinsames Formular
    /// fuer beides waere hier nicht dieselbe Maske mit weniger Feldern, sondern eine andere.
    [Parameter, EditorRequired] public TerminDto Termin { get; set; } = null!;

    private List<TerminartDto> terminarten = [];
    private List<KundeDto> kunden = [];
    private List<InstrumententypDto> typen = [];

    private string bezeichnung = "";
    private DateTime? datum;
    private int? terminartId;
    private int? kundeId;
    private string preis = "";
    private int? statusId;
    private bool oeffentlichSichtbar;
    private string treffpunkt = "";
    private string treffpunktUhrzeit = "";
    private string dauerGesamt = "";
    private string auftrittsort = "";
    private string auftrittsortUhrzeit = "";
    private string dauerAuftritt = "";
    private string ablaufplan = "";
    private DateTime? zusageAblaufdatum;
    private List<MindestbesetzungSchreibDto> zeilen = [];
    private int? neuerTypId;
    private int neueStimme = 1;
    private int neueAnzahl = 1;
    private string? fehler;

    /// Getrennt von `fehler`: `Speichern()` setzt `fehler` als Erstes auf null - ein
    /// Ladefehler der Nachschlagelisten verschwaende damit beim ersten Absenden, obwohl die
    /// Klapplisten weiterhin leer sind.
    private string? ladefehler;

    /// Nur beim ersten Parametersatz vorbelegen: Blazor ruft SetParametersAsync jedes Mal,
    /// wenn die Elternkomponente neu rendert - ein bedingungsloses Vorbelegen wuerfe eine
    /// halbfertige Eingabe zurueck.
    private TerminDto? zuletztVorbelegt;

    private IReadOnlyList<Auswahleintrag> Terminarten =>
        Auswahleintrag.Aus(terminarten, Termin.TerminartId, a => a.Id, a => a.Aktiv, a => a.Wert, a => a.Sortierung);

    /// Kunden haben kein Aktiv-Kennzeichen - alle stehen zur Auswahl.
    private IReadOnlyList<Auswahleintrag> Kunden =>
        [.. kunden.Select(k => new Auswahleintrag(k.Id, k.Name))];

    private IReadOnlyList<Auswahleintrag> Instrumententypen =>
        [.. typen.Where(t => t.Aktiv).Select(t => new Auswahleintrag(t.Id, t.Wert, t.Sortierung))];

    private static IReadOnlyList<Auswahleintrag> Statuswerte =>
        [.. Zusagedarstellung.AlleTermin.Select(s => new Auswahleintrag((int)s, Zusagedarstellung.Text(s)))];

    /// "#9" statt einer stillen Luecke - eine Zahl in der Zeile zeigt wenigstens, dass dort
    /// etwas steht, das sich nicht aufloesen liess.
    private string InstrumententypText(int id) =>
        typen.FirstOrDefault(t => t.Id == id)?.Wert ?? $"#{id}";

    /// `Pflichtfeld.Fehlt` arbeitet auf Zeichenketten; das Datum wird dafuer in eine
    /// uebersetzt.
    private string? DatumAlsText => datum is { } d ? Anzeige.Tagesdatum(d) : null;

    /// NEBENLAEUFIG, aber **ohne `Notfalls`**: Faellt eine der drei Nachschlagelisten aus,
    /// sagt das Formular es.
    ///
    /// `Fehlermeldung` statt eines `Ladezustand` um das Formular: Bezeichnung, Datum, Zeiten
    /// und Orte lassen sich weiter bearbeiten und speichern; nur die drei Klapplisten haben
    /// nichts anzubieten - und die Meldung steht dort, wo sie stehen.
    protected override async Task OnInitializedAsync() =>
        ladefehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            var terminartenAufgabe = Api.Terminarten();
            var kundenAufgabe = Api.Kunden();
            var typenAufgabe = Api.Instrumententypen();

            await Task.WhenAll(terminartenAufgabe, kundenAufgabe, typenAufgabe);

            terminarten = await terminartenAufgabe;
            kunden = await kundenAufgabe;
            typen = await typenAufgabe;
        });

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(Termin, zuletztVorbelegt)) return;
        zuletztVorbelegt = Termin;

        bezeichnung = Termin.Bezeichnung;
        datum = Termin.Datum;
        terminartId = Termin.TerminartId;
        kundeId = Termin.KundeId;
        preis = Geldbetrag.AlsEingabe(Termin.PreisCent);
        statusId = (int)Termin.Status;
        oeffentlichSichtbar = Termin.OeffentlichSichtbar;
        treffpunkt = Termin.Treffpunkt ?? "";
        treffpunktUhrzeit = Termin.TreffpunktUhrzeit ?? "";
        dauerGesamt = Termin.DauerGesamtMinuten?.ToString() ?? "";
        auftrittsort = Termin.Auftrittsort ?? "";
        auftrittsortUhrzeit = Termin.AuftrittsortUhrzeit ?? "";
        dauerAuftritt = Termin.DauerAuftrittMinuten?.ToString() ?? "";
        ablaufplan = Termin.Ablaufplan ?? "";
        zusageAblaufdatum = Termin.ZusageAblaufdatum;
        // Aus der LESEform in die SCHREIBform: Hier fallen `Id` und `TerminId` weg - das
        // API weist sie beim Zurueckschicken zurueck.
        zeilen = Mindestbesetzung.Aus(Termin.Mindestbesetzung);
    }

    /// Der Kundenwechsel belegt **nur leere Felder** vor - ein gefuelltes Feld wird nie
    /// ueberschrieben, sonst verloere man beim Wechsel des Auftraggebers eine von Hand
    /// eingetragene Abweichung.
    private void KundeGewaehlt(int? gewaehlt)
    {
        kundeId = gewaehlt;
        if (gewaehlt is not { } id) return;
        if (kunden.FirstOrDefault(k => k.Id == id) is not { } kunde) return;

        if (auftrittsort.Length == 0 && kunde.StandardAuftrittsort is { } a) auftrittsort = a;
        if (auftrittsortUhrzeit.Length == 0 && kunde.StandardAuftrittsortUhrzeit is { } az) auftrittsortUhrzeit = az;
        if (treffpunkt.Length == 0 && kunde.StandardTreffpunkt is { } t) treffpunkt = t;
        if (treffpunktUhrzeit.Length == 0 && kunde.StandardTreffpunktUhrzeit is { } tz) treffpunktUhrzeit = tz;
        if (ablaufplan.Length == 0 && kunde.StandardAblaufplan is { } p) ablaufplan = p;
        if (dauerGesamt.Length == 0 && kunde.StandardDauerGesamtMinuten is { } dg) dauerGesamt = dg.ToString();
        if (dauerAuftritt.Length == 0 && kunde.StandardDauerAuftrittMinuten is { } da) dauerAuftritt = da.ToString();
    }

    private void Hinzufuegen()
    {
        if (neuerTypId is not { } typ) return;
        zeilen.Add(new MindestbesetzungSchreibDto
        {
            InstrumententypId = typ, Stimme = neueStimme, Anzahl = neueAnzahl,
        });
        neuerTypId = null;
        neueStimme = 1;
        neueAnzahl = 1;
    }

    /// Entfernt GENAU DIESE Zeile, nicht die erste mit demselben Instrumententyp: Eine
    /// Besetzung darf denselben Typ in zwei Stimmen fuehren, und `Remove` auf einer Klasse
    /// vergleicht ueber die Referenz - das ist hier genau richtig.
    private void Entfernen(MindestbesetzungSchreibDto zeile) => zeilen.Remove(zeile);

    private async Task<bool> Speichern()
    {
        fehler = null;

        if (!Geldbetrag.VersucheCent(preis, out var preisCent))
        {
            fehler = "Der Preis muss eine Zahl ab 0 sein.";
            return false;
        }

        if (!FeldEingabe.VersucheMinuten(dauerGesamt, out var minutenGesamt) ||
            !FeldEingabe.VersucheMinuten(dauerAuftritt, out var minutenAuftritt))
        {
            fehler = "Die Dauer muss eine Zahl ab 0 Minuten sein.";
            return false;
        }

        if (terminartId is not { } art)
        {
            fehler = "Bitte eine Terminart auswählen.";
            return false;
        }

        try
        {
            await Api.TerminAendern(Termin.Id, Aenderungen(art, preisCent, minutenGesamt, minutenAuftritt));
            Rueckmeldung.Erfolg("Termin gespeichert.");
            return true;
        }
        catch (ApiFehler e)
        {
            fehler = e.Message;
            return false;
        }
        // Bewusst breit gefangen: Ein Verbindungsabbruch ist eine HttpRequestException, kein
        // ApiFehler, und liefe aus dem Submit-Handler in Blazors Sammelbehandlung - es gibt
        // kein ErrorBoundary im Projekt.
        catch (Exception)
        {
            fehler = "Das hat nicht geklappt. Bitte später noch einmal versuchen.";
            return false;
        }
    }

    private UpdateTerminDto Aenderungen(int art, int? preisCent, int? minutenGesamt, int? minutenAuftritt)
    {
        var tag = Kalendertag.AusEingabe(datum);
        var ablauf = Kalendertag.AusEingabe(zusageAblaufdatum);
        var status = statusId is { } id ? (TerminStatus)id : Termin.Status;

        return new UpdateTerminDto
        {
            Bezeichnung = FeldEingabe.Geaendert(bezeichnung, Termin.Bezeichnung),
            Datum = tag == Termin.Datum ? Feld<DateTime?>.Leer : Feld<DateTime?>.Mit(tag),
            TerminartId = art == Termin.TerminartId ? Feld<int?>.Leer : Feld<int?>.Mit(art),
            KundeId = kundeId == Termin.KundeId ? Feld<int?>.Leer : Feld<int?>.Mit(kundeId),
            PreisCent = preisCent == Termin.PreisCent ? Feld<int?>.Leer : Feld<int?>.Mit(preisCent),
            Status = status == Termin.Status ? Feld<TerminStatus?>.Leer : Feld<TerminStatus?>.Mit(status),
            OeffentlichSichtbar = oeffentlichSichtbar == Termin.OeffentlichSichtbar
                ? Feld<bool?>.Leer : Feld<bool?>.Mit(oeffentlichSichtbar),
            Auftrittsort = FeldEingabe.Geaendert(auftrittsort, Termin.Auftrittsort),
            AuftrittsortUhrzeit = FeldEingabe.Geaendert(auftrittsortUhrzeit, Termin.AuftrittsortUhrzeit),
            Treffpunkt = FeldEingabe.Geaendert(treffpunkt, Termin.Treffpunkt),
            TreffpunktUhrzeit = FeldEingabe.Geaendert(treffpunktUhrzeit, Termin.TreffpunktUhrzeit),
            DauerGesamtMinuten = minutenGesamt == Termin.DauerGesamtMinuten
                ? Feld<int?>.Leer : Feld<int?>.Mit(minutenGesamt),
            DauerAuftrittMinuten = minutenAuftritt == Termin.DauerAuftrittMinuten
                ? Feld<int?>.Leer : Feld<int?>.Mit(minutenAuftritt),
            Ablaufplan = FeldEingabe.Geaendert(ablaufplan, Termin.Ablaufplan),
            ZusageAblaufdatum = ablauf == Termin.ZusageAblaufdatum
                ? Feld<DateTime?>.Leer : Feld<DateTime?>.Mit(ablauf),
            // Der Vergleich prueft die SCHREIBform gegen die LESEform.
            Mindestbesetzung = Mindestbesetzung.Gleich(zeilen, Termin.Mindestbesetzung)
                ? Feld<List<MindestbesetzungSchreibDto>>.Leer
                : Feld<List<MindestbesetzungSchreibDto>>.Mit([.. zeilen]),
        };
    }
}
