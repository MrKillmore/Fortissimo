using Fortissimo.Shared.Json;
using Fortissimo.Shared.Mein;
using Fortissimo.Shared.Version;
using Fortissimo.Web.Api;
using Fortissimo.Web.Auth;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Mein;

[Authorize]
public partial class Profil
{
    // Voll qualifiziert: "Api" ist zugleich der Namensraum (Fortissimo.Web.Api) und die
    // Klasse darin - im Namensraum Fortissimo.Web.Seiten.Mein (ebenfalls unter
    // Fortissimo.Web) gewinnt der umschliessende Namensraum vor dem using, der bare
    // Typname waere CS0118.
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;
    [Inject] private FortissimoAuthStateProvider Zustand { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    private sealed record Zeile(string Label, Func<MeinProfilDto, string> Wert);

    private static readonly Zeile[] Kontaktzeilen =
    [
        new("Straße", p => p.Strasse ?? "–"),
        new("PLZ", p => p.Plz ?? "–"),
        new("Ort", p => p.Ort ?? "–"),
        new("Telefon", p => p.Telefon ?? "–"),
        new("E-Mail", p => p.Email ?? "–"),
    ];

    private static readonly Zeile[] Stammdatenzeilen =
    [
        new("Mitgliedsnummer", p => p.Mitgliedsnummer ?? "–"),
        new("Name", p => $"{p.Vorname} {p.Nachname}"),
        new("Status", p => p.Mitgliedsstatus),
        new("Eintrittsdatum", p => p.Eintrittsdatum is { } d ? Anzeige.Tagesdatum(d) : "–"),
        new("Register", p => p.Register ?? "–"),
        new("Probenreihe", p => p.Probenreihe ?? "–"),
    ];

    private MeinProfilDto? profil;
    private VersionsInfo? version;
    private bool laeuft = true;
    private string? fehler;
    private string? emailWahlFehler;

    protected override async Task OnInitializedAsync()
    {
        await Laden();
        await LadeVersion();
    }

    private async Task Laden()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => profil = await Api.MeinProfil());
        laeuft = false;
    }

    /// Ohne Backend keine Nummer: Antwortet es nicht oder unerwartet, bleibt die
    /// Versionszeile einfach weg. `Ladehelfer.Fehlermeldung` liefert nur eine Zeichenkette,
    /// die hier bewusst verworfen wird - ein Nebenwert rechtfertigt keine Fehleranzeige.
    private async Task LadeVersion() => await Ladehelfer.Fehlermeldung(async () => version = await Api.Version());

    /// Fuehrt auf die Kontaktdaten-Seite - seit dem 2026-09-15 gibt es keinen Dialog mehr
    /// ("ALLE Formulare sollen Einzelseiten sein"). Sie kehrt nach dem Speichern hierher
    /// zurueck, und diese Seite laedt dann von selbst neu.
    private void KontaktdatenAendern() => Navigation.NavigateTo("/mein/kontaktdaten");

    /// Wie Laden(), nur ohne den Ganzseiten-Ladezustand (`laeuft`). Ein Fehlschlag bleibt
    /// aber genauso sichtbar: `fehler` wird gesetzt, `Ladezustand` zeigt ihn. Alles andere
    /// waere ein stiller Widerspruch zwischen der Rueckmeldung "gespeichert" und einer
    /// Anzeige, die nicht mehr dem Serverstand entspricht.
    private async Task LadeLeise() => fehler = await Ladehelfer.Fehlermeldung(async () => profil = await Api.MeinProfil());

    /// Speichert sofort, ohne Dialog - die Wahl ist ein einzelner Schalter, kein
    /// Formular. Schlaegt das Speichern fehl, springt der Schalter auf den vorherigen
    /// Stand zurueck, weil `profil` unveraendert bleibt.
    private async Task EmailWahlGeaendert(bool wert)
    {
        emailWahlFehler = null;
        try
        {
            profil = await Api.UpdateProfil(new UpdateProfilDto { BenachrichtigungPerEmail = Feld<bool?>.Mit(wert) });
            Rueckmeldung.Erfolg(wert ? "Du bekommst jetzt zusätzlich E-Mails." : "Benachrichtigung per E-Mail abgeschaltet.");
        }
        catch (ApiFehler e)
        {
            emailWahlFehler = e.Message;
        }
    }

    /// Einziger Abmelden-Weg im gesamten Mitgliederbereich. `Zustand.Abmelden()` leert
    /// Zugangstoken (Speicher) und Erneuerungstoken (Browserspeicher), danach zur
    /// Anmeldeseite.
    private async Task Abmelden()
    {
        await Zustand.Abmelden();
        Navigation.NavigateTo("/anmelden", replace: true);
    }

    private static string Instrumentenzeile(MeinInstrumentenzuordnungDto z) =>
        $"{z.Vortragsart}: {z.Instrumententyp}, {z.Stimme}. Stimme";

    private static string Ausruestungszeile(MeinAusruestungDto g)
    {
        var text = g.Auspraegung is null ? g.Typ : $"{g.Typ}, {g.Auspraegung}";
        if (g.Ausgabedatum is { } datum) text += $" · ausgegeben am {Anzeige.Tagesdatum(datum)}";
        return text;
    }
}
