using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Users;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class BenutzerFormular
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    /// `null` heisst anlegen.
    [Parameter] public BenutzerDto? Konto { get; set; }

    [Parameter, EditorRequired] public IReadOnlyList<Auswahleintrag> Mitglieder { get; set; } = [];

    /// Liefert die im Mitgliederbestand hinterlegte E-Mail-Adresse - oder `null`, wenn dort
    /// keine steht. Wird beim Anlegen als Vorschlag ins E-Mail-Feld uebernommen (Wunsch des
    /// Nutzers vom 2026-09-18: "meistens aus dem Mitglieder-Bestand").
    ///
    /// Eine `Func` statt einer fertigen Liste: Der Aufrufer hat die Mitglieder ohnehin schon
    /// geladen, und ein zweiter Datensatz hier waere einer, der mit dem ersten auseinanderlaeuft.
    [Parameter] public Func<int, string?>? EMailZumMitglied { get; set; }

    private string email = "";

    /// Was zuletzt aus dem Mitglied uebernommen wurde. Daran haengt die einzige Regel, die
    /// der Vorschlag braucht: **Eine von Hand eingetippte Adresse wird nie ueberschrieben.**
    /// Steht im Feld noch der vorherige Vorschlag (oder gar nichts), darf der neue ihn
    /// ersetzen; hat jemand selbst getippt, bleibt das stehen.
    private string? uebernommenerVorschlag;

    /// Vorbelegt mit der engsten Rolle: Ein neues Konto soll im Zweifel zu wenig duerfen
    /// und nicht zu viel.
    private Role rolle = Role.MITGLIED;

    private int? mitgliedId;
    private bool aktiv = true;
    private string passwort = "";
    private string neuesPasswort = "";

    /// Vorbelegt mit "ja" (Entscheidung des Nutzers vom 2026-09-16): Der Regelfall ist,
    /// dass die Person ihre Zugangsdaten selbst bekommt - genau das war der Anlass. Wer
    /// jemanden ohnehin persönlich trifft, wählt es ab.
    private bool einladungSenden = true;

    private string? fehler;

    /// Von hier zum Mitglied springen, ohne das angefangene Formular zu verlieren.
    /// Methodengruppe statt Lambda im Razor - ein Lambda dort waere CS8917 (kein Zieltyp).
    private static string ZumMitglied(int id) => $"/mitglieder/{id}/bearbeiten";

    protected override void OnInitialized()
    {
        if (Konto is null) return;
        email = Konto.Email;
        rolle = Konto.Role;
        mitgliedId = Konto.Mitglied?.Id;
        aktiv = Konto.Aktiv;
    }

    /// Reagiert auf die Wahl eines Mitglieds: Steht dort eine E-Mail-Adresse, wird sie
    /// vorgeschlagen.
    ///
    /// **Nur beim Anlegen** (`Konto is null`). Beim Bearbeiten waere es ein Griff in ein
    /// bestehendes Konto: Wer dort das zugeordnete Mitglied wechselt, will die
    /// Anmeldeadresse nicht unbedingt mitwechseln - und die Adresse ist der Schluessel, mit
    /// dem sich jemand anmeldet.
    private void MitgliedGewaehlt(int? gewaehlt)
    {
        mitgliedId = gewaehlt;
        if (Konto is not null || EMailZumMitglied is null) return;

        var handgetippt = !string.IsNullOrWhiteSpace(email) && email != uebernommenerVorschlag;
        if (handgetippt) return;

        // Ohne Adresse am Mitglied bleibt stehen, was da ist - ein Vorschlag, der ein Feld
        // leert, ist keiner.
        if (gewaehlt is { } id && EMailZumMitglied(id) is { Length: > 0 } vorschlag)
        {
            email = vorschlag;
            uebernommenerVorschlag = vorschlag;
        }
    }

    private async Task<bool> Speichern()
    {
        fehler = null;
        if (string.IsNullOrWhiteSpace(email))
        {
            fehler = "E-Mail-Adresse ist erforderlich.";
            return false;
        }

        // Nur wenn das Feld auch sichtbar ist. Wird eingeladen, erzeugt die Oberfläche das
        // Passwort gleich selbst (siehe unten) - danach zu verlangen, dass jemand eines
        // eintippt, wäre eine Hürde ohne Zweck.
        if (Konto is null && !einladungSenden && passwort.Length < Passwortregeln.Mindestlaenge)
        {
            fehler = $"Das Passwort muss mindestens {Passwortregeln.Mindestlaenge} Zeichen lang sein.";
            return false;
        }

        try
        {
            if (Konto is null)
            {
                var neu = await Api.BenutzerAnlegen(new CreateUserDto
                {
                    Email = email.Trim(),
                    // Bei einer Einladung ein zufälliges, das niemand je erfährt: Das Konto
                    // braucht einen Hash, aber angemeldet wird sich damit nicht - die Person
                    // vergibt ihr Passwort über den Link. Ein festes „Platzhalterpasswort"
                    // wäre für jedes Konto dasselbe und damit ein offenes Tor.
                    Passwort = einladungSenden ? Passwortgenerator.Erzeuge() : passwort,
                    Role = rolle,
                    MitgliedId = mitgliedId,
                    EinladungSenden = einladungSenden,
                });
                Rueckmeldung.Erfolg(einladungSenden
                    ? "Benutzer angelegt — die Zugangsdaten sind unterwegs."
                    : "Benutzer angelegt.");
                // Nach dem Anlegen auf den neuen Datensatz, nicht zurueck in die Liste
                // (Nutzer am 2026-09-19). Dort steht, was als Naechstes zu tun ist - und
                // wer auf der Neu-Seite bliebe, legte beim zweiten Klick ein zweites an.
                Navigation.NavigateTo($"/benutzer/{neu.Id}/bearbeiten");
            }
            else
            {
                await Api.BenutzerAendern(Konto.Id, Aenderungen(Konto));
                Rueckmeldung.Erfolg("Benutzer gespeichert.");
            }

            return true;
        }
        catch (ApiFehler e)
        {
            fehler = e.Message;
            return false;
        }
    }

    /// Eigener Endpunkt, eigener Knopf - das Zuruecksetzen ist kein Teil des Speicherns.
    /// Die Seite bleibt danach stehen: Ohne Einladungsmail muss der Administrator das
    /// erzeugte Passwort noch ablesen koennen.
    private async Task PasswortSetzen()
    {
        fehler = null;
        if (Konto is null || neuesPasswort.Length < Passwortregeln.Mindestlaenge)
        {
            fehler = $"Das Passwort muss mindestens {Passwortregeln.Mindestlaenge} Zeichen lang sein.";
            return;
        }

        try
        {
            await Api.BenutzerPasswortSetzen(Konto.Id, neuesPasswort, einladungSenden);
            Rueckmeldung.Erfolg(einladungSenden
                ? "Passwort gesetzt — die Person bekommt einen Link, um selbst eines zu vergeben."
                : "Passwort gesetzt — die Person muss es beim nächsten Anmelden ändern.");
        }
        catch (ApiFehler e)
        {
            fehler = e.Message;
        }
    }

    /// <summary>
    /// Löscht das Konto nach Rückfrage. **Nicht dasselbe wie Deaktivieren:** Ein
    /// deaktiviertes Konto lässt sich wieder einschalten, ein gelöschtes ist weg. Deshalb
    /// nennt die Rückfrage ausdrücklich, was bleibt - das Mitglied - und was geht.
    /// </summary>
    private Task Loeschen()
    {
        if (Konto is null) return Task.CompletedTask;
        var parameter = new DialogParameters<RueckfrageDialog>
        {
            { x => x.Frage, $"Soll das Benutzerkonto „{Konto.Email}“ wirklich gelöscht werden? "
                          + "Das zugeordnete Mitglied bleibt bestehen und verliert nur seinen Zugang. "
                          + "Rückgängig machen lässt sich das nicht." },
            { x => x.Tun, () => Api.BenutzerLoeschen(Konto.Id) },
            { x => x.ErfolgsMeldung, "Benutzerkonto gelöscht." },
        };
        return DialogService.ZeigenUndNeuLaden("Benutzerkonto löschen", parameter,
            () => { Navigation.NavigateTo("/benutzer"); return Task.CompletedTask; });
    }

    /// E-Mail, Rolle und Aktiv-Schalter koennen fachlich nicht auf null gesetzt werden; nur
    /// die Mitglied-Verknuepfung laesst sich loesen - dafuer geht dort ein ausdrueckliches
    /// null hinaus.
    private UpdateUserDto Aenderungen(BenutzerDto alt) => new()
    {
        Email = FeldEingabe.Geaendert(email, alt.Email),
        Role = rolle == alt.Role ? Feld<Role?>.Leer : Feld<Role?>.Mit(rolle),
        Aktiv = aktiv == alt.Aktiv ? Feld<bool?>.Leer : Feld<bool?>.Mit(aktiv),
        MitgliedId = mitgliedId == alt.Mitglied?.Id ? Feld<int?>.Leer : Feld<int?>.Mit(mitgliedId),
    };
}
