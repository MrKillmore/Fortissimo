using Fortissimo.Shared.Mitglieder;
using Fortissimo.Shared.Users;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Verwaltung;

/// Benutzerkonten legt ausschliesslich der Administrator an - es gibt keine
/// Selbstregistrierung (Merker fortissimo-rechtemodell-granularitaet).
public partial class Benutzer
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    private List<BenutzerDto> konten = [];
    private List<MitgliedDto> mitglieder = [];
    private bool laeuft = true;
    private string? fehler;

    private static string MitgliedText(BenutzerDto konto) =>
        konto.Mitglied is { } m ? $"{m.Vorname} {m.Nachname}" : "–";

    /// Alle DTO-Felder ausser Id stehen bereit. TokenVersion und MussPasswortAendern sind
    /// selten gebraucht, aber genau dann wichtig, wenn jemand sich nicht anmelden kann -
    /// deshalb verborgen statt weggelassen.
    private static List<Spalte<BenutzerDto>> Spalten =>
    [
        new("E-Mail", k => k.Email),
        new("Rolle", k => Rollen.Text(k.Role)),
        new("Mitglied", MitgliedText),
        new("Status", k => k.Aktiv ? "Aktiv" : "Inaktiv"),
        new("Passwortwechsel fällig", k => k.MussPasswortAendern ? "Ja" : "Nein", StandardVerborgen: true),
        new("Token-Stand", k => k.TokenVersion.ToString(), StandardVerborgen: true, Sortwert: k => k.TokenVersion),
        new("Angelegt", k => Anzeige.Zeitpunkt(k.CreatedAt), StandardVerborgen: true, Sortwert: k => k.CreatedAt),
    ];

    protected override Task OnInitializedAsync() => Laden();

    private async Task Laden()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            konten = await Api.Benutzer();
            mitglieder = await Api.Mitglieder();
        });
        laeuft = false;
    }

    /// Fuehrt auf die Formularseite - seit dem 2026-09-15 gibt es keinen Dialog mehr.
    private void Bearbeiten(BenutzerDto? konto) =>
        Navigation.NavigateTo(konto is null ? "/benutzer/neu" : $"/benutzer/{konto.Id}/bearbeiten");
}
