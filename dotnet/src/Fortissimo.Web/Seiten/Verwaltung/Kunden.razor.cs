using Fortissimo.Shared.Kunden;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class Kunden
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    private List<KundeDto> kunden = [];
    private bool laeuft = true;
    private string? fehler;

    /// Als Methodengruppe, nicht als Lambda im Markup - dieselbe Falle wie bei
    /// Musikstuecke.KennungVon (CS8917).
    private static int KennungVon(KundeDto k) => k.Id;

    /// Alle DTO-Felder sind als Spalte verfuegbar, sichtbar bleiben vier; alles Weitere ist
    /// ueber die Spaltenauswahl erreichbar. Id und AltId haben keine Spalte - die eine ist
    /// die Kennung der Zeile, die andere eine Altsystem-Nummer; beide sind keine Felder
    /// fuer den Anwender.
    private static List<Spalte<KundeDto>> Spalten =>
    [
        new("Name", k => k.Name),
        new("Ansprechpartner", k => k.Ansprechpartner ?? "–"),
        new("Ort", k => k.Ort ?? "–"),
        new("Status", k => Kundenstatus.Text(k.Status)),
        new("Telefon", k => k.Telefon ?? "–", StandardVerborgen: true),
        new("E-Mail", k => k.Email ?? "–", StandardVerborgen: true),
        new("Straße", k => k.Strasse ?? "–", StandardVerborgen: true),
        new("PLZ", k => k.Plz ?? "–", StandardVerborgen: true),
        new("Standard-Auftrittsort", k => k.StandardAuftrittsort ?? "–", StandardVerborgen: true),
        // Die beiden Uhrzeiten sind im DTO Zeichenketten ("14:00"), keine DateTime - sie
        // gehen unveraendert in die Zelle.
        new("Standard-Auftrittszeit", k => k.StandardAuftrittsortUhrzeit ?? "–", StandardVerborgen: true),
        new("Standard-Treffpunkt", k => k.StandardTreffpunkt ?? "–", StandardVerborgen: true),
        new("Standard-Treffpunktzeit", k => k.StandardTreffpunktUhrzeit ?? "–", StandardVerborgen: true),
        new("Standard-Ablaufplan", k => k.StandardAblaufplan ?? "–", StandardVerborgen: true),
        new("Standard-Dauer gesamt", k => k.StandardDauerGesamtMinuten is { } m ? $"{m} min" : "–",
            StandardVerborgen: true, Sortwert: k => k.StandardDauerGesamtMinuten),
        new("Standard-Dauer Auftritt", k => k.StandardDauerAuftrittMinuten is { } m ? $"{m} min" : "–",
            StandardVerborgen: true, Sortwert: k => k.StandardDauerAuftrittMinuten),
        new("Angelegt", k => Anzeige.Zeitpunkt(k.CreatedAt), StandardVerborgen: true,
            Sortwert: k => k.CreatedAt),
    ];

    protected override async Task OnInitializedAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => kunden = await Api.Kunden());
        laeuft = false;
    }

    private void Oeffnen(KundeDto k) => Navigation.NavigateTo($"/kunden/{k.Id}/bearbeiten");
}
