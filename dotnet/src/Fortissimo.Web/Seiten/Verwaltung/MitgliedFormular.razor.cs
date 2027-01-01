using Fortissimo.Shared.Json;
using Fortissimo.Shared.Probenreihen;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class MitgliedFormular
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    /// `null` heisst anlegen.
    [Parameter] public MitgliedDto? Mitglied { get; set; }

    private IReadOnlyList<Auswahleintrag> anreden = [];
    private IReadOnlyList<Auswahleintrag> geschlechter = [];
    private IReadOnlyList<Auswahleintrag> statuswerte = [];
    private IReadOnlyList<Auswahleintrag> registerwerte = [];

    private string vorname = "";
    private string nachname = "";
    private string mitgliedsnummer = "";
    private int? anredeId;
    private int? geschlechtId;
    private DateTime? geburtsdatum;
    private string strasse = "";
    private string plz = "";
    private string ort = "";
    private string telefon = "";
    private string email = "";
    private DateTime? eintrittsdatum;
    private DateTime? austrittsdatum;
    private int? mitgliedsstatusId;
    private int? registerId;
    private string? fehler;

    /// Getrennt von `fehler`: `Speichern()` setzt `fehler` als Erstes auf null - ein
    /// Ladefehler der Auswahlfelder verschwaende damit beim ersten Absenden, obwohl die
    /// Listen weiterhin leer sind.
    private string? ladefehler;

    /// Der zuletzt vorbelegte Datensatz. Ohne ihn belegte `OnParametersSet` die Felder bei
    /// JEDEM Parametersatz neu - Blazor ruft ihn bei jedem Rendern der Elternseite, auch
    /// wenn `Mitglied` dieselbe Instanz bleibt; die halbfertige Eingabe waere danach weg.
    private MitgliedDto? zuletztVorbelegt;

    protected override void OnParametersSet()
    {
        if (Mitglied is not { } m || ReferenceEquals(m, zuletztVorbelegt)) return;
        zuletztVorbelegt = m;
        vorname = m.Vorname;
        nachname = m.Nachname;
        mitgliedsnummer = m.Mitgliedsnummer ?? "";
        anredeId = m.AnredeId;
        geschlechtId = m.GeschlechtId;
        geburtsdatum = m.Geburtsdatum;
        strasse = m.Strasse ?? "";
        plz = m.Plz ?? "";
        ort = m.Ort ?? "";
        telefon = m.Telefon ?? "";
        email = m.Email ?? "";
        eintrittsdatum = m.Eintrittsdatum;
        austrittsdatum = m.Austrittsdatum;
        mitgliedsstatusId = m.MitgliedsstatusId;
        registerId = m.RegisterId;
    }

    protected override async Task OnInitializedAsync()
    {
        // Der Rueckgabewert wird ausgewertet: Fallen die Nachschlagewerke aus, stuenden
        // vier leere Klapplisten da - ohne jede Meldung.
        //
        // NEBENLAEUFIG, nicht nacheinander: Keine der vier Abfragen haengt von einer
        // anderen ab; sequenziell kostete das Oeffnen des Formulars vier Umlaeufe
        // hintereinander.
        ladefehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            var anredenAufgabe = Nachschlag("anreden", Mitglied?.AnredeId);
            var geschlechtAufgabe = Nachschlag("geschlecht", Mitglied?.GeschlechtId);
            var statusAufgabe = Nachschlag("mitgliedsstatus", Mitglied?.MitgliedsstatusId);
            var registerAufgabe = Nachschlag("register-stimmlagen", Mitglied?.RegisterId);

            await Task.WhenAll(anredenAufgabe, geschlechtAufgabe, statusAufgabe, registerAufgabe);

            anreden = await anredenAufgabe;
            geschlechter = await geschlechtAufgabe;
            statuswerte = await statusAufgabe;
            registerwerte = await registerAufgabe;
        });
    }

    /// Aktive Werte plus der aktuell zugeordnete - die Regel fuer abschaltbare
    /// Nachschlagewerte steht einmal in Auswahleintrag.Aus und wird hier nur angewandt.
    private async Task<IReadOnlyList<Auswahleintrag>> Nachschlag(string kategorie, int? aktuelle) =>
        Auswahleintrag.Aus(await Api.Stammdaten(kategorie, auchInaktive: true), aktuelle,
            w => w.Id, w => w.Aktiv, w => w.Wert, w => w.Sortierung);

    private async Task<bool> Speichern()
    {
        fehler = null;
        if (mitgliedsstatusId is null)
        {
            fehler = "Bitte einen Mitgliedsstatus auswählen.";
            return false;
        }

        try
        {
            if (Mitglied is null)
            {
                var neu = await Api.MitgliedAnlegen(new CreateMitgliedDto
                {
                    // Ohne eigenes Trim: Beide Setzer von CreateMitgliedDto trimmen selbst,
                    // und das DTO liegt in Fortissimo.Shared - es wirkt schon im Browser.
                    Vorname = vorname,
                    Nachname = nachname,
                    Mitgliedsnummer = FeldEingabe.Leer(mitgliedsnummer),
                    AnredeId = anredeId,
                    GeschlechtId = geschlechtId,
                    Geburtsdatum = Kalendertag.AusEingabe(geburtsdatum),
                    Strasse = FeldEingabe.Leer(strasse),
                    Plz = FeldEingabe.Leer(plz),
                    Ort = FeldEingabe.Leer(ort),
                    Telefon = FeldEingabe.Leer(telefon),
                    Email = FeldEingabe.Leer(email),
                    Eintrittsdatum = Kalendertag.AusEingabe(eintrittsdatum),
                    Austrittsdatum = Kalendertag.AusEingabe(austrittsdatum),
                    MitgliedsstatusId = mitgliedsstatusId,
                    RegisterId = registerId,
                });
                Rueckmeldung.Erfolg("Mitglied angelegt.");
                // Nicht zurueck in die Liste, sondern auf die Bearbeiten-Seite, wo
                // Instrumente, Erziehungsberechtigte und Dateien stehen - genau das, was nach
                // dem Anlegen als Naechstes zu tun ist. Wie bei Musikstueck und Kunde.
                Navigation.NavigateTo($"/mitglieder/{neu.Id}/bearbeiten");
            }
            else
            {
                await Api.MitgliedAendern(Mitglied.Id, Aenderungen(Mitglied));
                Rueckmeldung.Erfolg("Mitglied gespeichert.");
            }

            return true;
        }
        catch (ApiFehler e)
        {
            fehler = e.Message;
            return false;
        }
    }

    /// Nur geaenderte Felder gehen hinaus - und die GET-Antwort nie unveraendert zurueck:
    /// `MitgliedDto` traegt Id, UserId, CreatedAt, AltId und Minderjaehrig, die
    /// `UpdateMitgliedDto` gar nicht kennt; unbekannte Felder weist der Server ab.
    private UpdateMitgliedDto Aenderungen(MitgliedDto alt)
    {
        var geburt = Kalendertag.AusEingabe(geburtsdatum);
        var eintritt = Kalendertag.AusEingabe(eintrittsdatum);
        var austritt = Kalendertag.AusEingabe(austrittsdatum);
        return new UpdateMitgliedDto
        {
            Vorname = FeldEingabe.Geaendert(vorname, alt.Vorname),
            Nachname = FeldEingabe.Geaendert(nachname, alt.Nachname),
            Mitgliedsnummer = FeldEingabe.Geaendert(mitgliedsnummer, alt.Mitgliedsnummer),
            AnredeId = anredeId == alt.AnredeId ? Feld<int?>.Leer : Feld<int?>.Mit(anredeId),
            GeschlechtId = geschlechtId == alt.GeschlechtId ? Feld<int?>.Leer : Feld<int?>.Mit(geschlechtId),
            Geburtsdatum = geburt == alt.Geburtsdatum ? Feld<DateTime?>.Leer : Feld<DateTime?>.Mit(geburt),
            Strasse = FeldEingabe.Geaendert(strasse, alt.Strasse),
            Plz = FeldEingabe.Geaendert(plz, alt.Plz),
            Ort = FeldEingabe.Geaendert(ort, alt.Ort),
            Telefon = FeldEingabe.Geaendert(telefon, alt.Telefon),
            Email = FeldEingabe.Geaendert(email, alt.Email),
            Eintrittsdatum = eintritt == alt.Eintrittsdatum ? Feld<DateTime?>.Leer : Feld<DateTime?>.Mit(eintritt),
            Austrittsdatum = austritt == alt.Austrittsdatum ? Feld<DateTime?>.Leer : Feld<DateTime?>.Mit(austritt),
            MitgliedsstatusId = mitgliedsstatusId == alt.MitgliedsstatusId
                ? Feld<int?>.Leer : Feld<int?>.Mit(mitgliedsstatusId),
            RegisterId = registerId == alt.RegisterId ? Feld<int?>.Leer : Feld<int?>.Mit(registerId),
        };
    }

}
