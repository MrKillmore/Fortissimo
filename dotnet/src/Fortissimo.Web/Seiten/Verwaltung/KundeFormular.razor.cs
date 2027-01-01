using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Kunden;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class KundeFormular
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    /// `null` heisst anlegen.
    [Parameter] public KundeDto? Kunde { get; set; }

    /// Der Status ist ein Enum mit zwei Werten - das Auswahlfeld arbeitet mit int-Ids,
    /// deshalb die Umrechnung ueber den Enum-Wert selbst. Auswahlfeld statt MudSelect, weil
    /// es ueberall sonst im Projekt steht und damit dieselbe Bedienung hat.
    private static IReadOnlyList<Auswahleintrag> Statuswerte =>
        [.. Kundenstatus.Alle.Select(s => new Auswahleintrag((int)s, Kundenstatus.Text(s)))];

    private string name = "";
    private int? statusId = (int)KundeStatus.ERSTANFRAGE;
    private string ansprechpartner = "";
    private string strasse = "";
    private string plz = "";
    private string ort = "";
    private string telefon = "";
    private string email = "";
    private string standardAuftrittsort = "";
    private string standardAuftrittsortUhrzeit = "";
    private string standardTreffpunkt = "";
    private string standardTreffpunktUhrzeit = "";
    private string standardAblaufplan = "";
    private string standardDauerGesamt = "";
    private string standardDauerAuftritt = "";
    private string? fehler;

    /// Nur beim ersten Parametersatz vorbelegen: Blazor ruft SetParametersAsync jedes Mal,
    /// wenn die Elternkomponente neu rendert - ein bedingungsloses Vorbelegen wuerfe eine
    /// halbfertige Eingabe zurueck.
    private KundeDto? zuletztVorbelegt;

    protected override void OnParametersSet()
    {
        if (Kunde is not { } k || ReferenceEquals(k, zuletztVorbelegt)) return;
        zuletztVorbelegt = k;
        name = k.Name;
        statusId = (int)k.Status;
        ansprechpartner = k.Ansprechpartner ?? "";
        strasse = k.Strasse ?? "";
        plz = k.Plz ?? "";
        ort = k.Ort ?? "";
        telefon = k.Telefon ?? "";
        email = k.Email ?? "";
        standardAuftrittsort = k.StandardAuftrittsort ?? "";
        standardAuftrittsortUhrzeit = k.StandardAuftrittsortUhrzeit ?? "";
        standardTreffpunkt = k.StandardTreffpunkt ?? "";
        standardTreffpunktUhrzeit = k.StandardTreffpunktUhrzeit ?? "";
        standardAblaufplan = k.StandardAblaufplan ?? "";
        standardDauerGesamt = k.StandardDauerGesamtMinuten?.ToString() ?? "";
        standardDauerAuftritt = k.StandardDauerAuftrittMinuten?.ToString() ?? "";
    }

    private async Task<bool> Speichern()
    {
        fehler = null;

        if (!FeldEingabe.VersucheMinuten(standardDauerGesamt, out var dauerGesamt) ||
            !FeldEingabe.VersucheMinuten(standardDauerAuftritt, out var dauerAuftritt))
        {
            fehler = "Die Dauer muss eine Zahl ab 0 Minuten sein.";
            return false;
        }

        try
        {
            if (Kunde is null)
            {
                var neu = await Api.KundeAnlegen(new CreateKundeDto
                {
                    // Muss getrimmt hinaus: Beim Aendern trimmt FeldEingabe.Geaendert beide
                    // Seiten und saehe keine Aenderung mehr - ein Name mit Randleerzeichen
                    // bliebe sonst dauerhaft stehen.
                    Name = name.Trim(),
                    Ansprechpartner = FeldEingabe.Leer(ansprechpartner),
                    Strasse = FeldEingabe.Leer(strasse),
                    Plz = FeldEingabe.Leer(plz),
                    Ort = FeldEingabe.Leer(ort),
                    Telefon = FeldEingabe.Leer(telefon),
                    Email = FeldEingabe.Leer(email),
                });
                Rueckmeldung.Erfolg("Kunde angelegt.");
                // Gleich auf die Bearbeiten-Seite, wo die Vorbelegungen und die Dateien stehen.
                Navigation.NavigateTo($"/kunden/{neu.Id}/bearbeiten");
            }
            else
            {
                await Api.KundeAendern(Kunde.Id, Aenderungen(Kunde, dauerGesamt, dauerAuftritt));
                Rueckmeldung.Erfolg("Kunde gespeichert.");
            }

            return true;
        }
        catch (ApiFehler e)
        {
            fehler = e.Message;
            return false;
        }
    }

    private UpdateKundeDto Aenderungen(KundeDto alt, int? dauerGesamt, int? dauerAuftritt)
    {
        var status = statusId is { } id ? (KundeStatus)id : alt.Status;
        return new UpdateKundeDto
        {
            Name = FeldEingabe.Geaendert(name, alt.Name),
            Status = status == alt.Status ? Feld<KundeStatus?>.Leer : Feld<KundeStatus?>.Mit(status),
            Ansprechpartner = FeldEingabe.Geaendert(ansprechpartner, alt.Ansprechpartner),
            Strasse = FeldEingabe.Geaendert(strasse, alt.Strasse),
            Plz = FeldEingabe.Geaendert(plz, alt.Plz),
            Ort = FeldEingabe.Geaendert(ort, alt.Ort),
            Telefon = FeldEingabe.Geaendert(telefon, alt.Telefon),
            Email = FeldEingabe.Geaendert(email, alt.Email),
            StandardAuftrittsort = FeldEingabe.Geaendert(standardAuftrittsort, alt.StandardAuftrittsort),
            StandardAuftrittsortUhrzeit = FeldEingabe.Geaendert(standardAuftrittsortUhrzeit, alt.StandardAuftrittsortUhrzeit),
            StandardTreffpunkt = FeldEingabe.Geaendert(standardTreffpunkt, alt.StandardTreffpunkt),
            StandardTreffpunktUhrzeit = FeldEingabe.Geaendert(standardTreffpunktUhrzeit, alt.StandardTreffpunktUhrzeit),
            StandardAblaufplan = FeldEingabe.Geaendert(standardAblaufplan, alt.StandardAblaufplan),
            StandardDauerGesamtMinuten = dauerGesamt == alt.StandardDauerGesamtMinuten
                ? Feld<int?>.Leer : Feld<int?>.Mit(dauerGesamt),
            StandardDauerAuftrittMinuten = dauerAuftritt == alt.StandardDauerAuftrittMinuten
                ? Feld<int?>.Leer : Feld<int?>.Mit(dauerAuftritt),
        };
    }
}
