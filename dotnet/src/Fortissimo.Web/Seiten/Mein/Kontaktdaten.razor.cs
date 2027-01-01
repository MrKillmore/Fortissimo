using Fortissimo.Shared.Json;
using Fortissimo.Shared.Mein;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Mein;

/// Der Dialog fuer Straße/PLZ/Ort/Telefon/E-Mail - oeffnet sich ueber "Ändern" auf der
/// Profilseite, nie als Formular neben der Uebersicht (mobile first). Das `&lt;EditForm&gt;`,
/// den Sperrzustand und das Schliessen traegt `FormularDialog` selbst - hier bleibt nur
/// die Uebersetzung von "was hat der Benutzer angefasst" in Feld&lt;T&gt;.
public partial class Kontaktdaten
{
    // Voll qualifiziert: "Api" ist zugleich der Namensraum (Fortissimo.Web.Api) und die
    // Klasse darin - im Namensraum Fortissimo.Web.Seiten.Mein (ebenfalls unter
    // Fortissimo.Web) gewinnt der umschliessende Namensraum vor dem using, der bare
    // Typname waere CS0118.
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    /// Das Profil laedt diese Seite selbst - als Dialog bekam sie es vom Profil gereicht.
    private MeinProfilDto? Profil { get; set; }

    private bool laeuft = true;
    private string? fehler;

    private MeinProfilDto ausgangswert = null!;
    private string strasse = "";
    private string plz = "";
    private string ort = "";
    private string telefon = "";
    private string email = "";

    /// Laedt das Profil selbst - als Dialog bekam es diese Komponente gereicht. Nach dem
    /// Speichern fuehrt der Weg zurueck auf die Profilseite, die dann ohnehin neu laedt.
    protected override async Task OnInitializedAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => Profil = await Api.MeinProfil());
        laeuft = false;
        if (Profil is null) return;

        ausgangswert = Profil;
        strasse = ausgangswert.Strasse ?? "";
        plz = ausgangswert.Plz ?? "";
        ort = ausgangswert.Ort ?? "";
        telefon = ausgangswert.Telefon ?? "";
        email = ausgangswert.Email ?? "";
    }

    /// Nur was der Benutzer angefasst hat, geht hinaus - und was er geleert hat, geht als
    /// ausdrueckliches null hinaus. Genau dafuer gibt es Feld<T>: "fehlt" heisst "nicht
    /// aendern", "null" heisst "loeschen". Alle vier Spalten sind bei Mitglied nullable,
    /// ein null loescht sie also zu Recht.
    private UpdateProfilDto Aenderungen() => new()
    {
        Strasse = FeldEingabe.Geaendert(strasse, ausgangswert.Strasse),
        Plz = FeldEingabe.Geaendert(plz, ausgangswert.Plz),
        Ort = FeldEingabe.Geaendert(ort, ausgangswert.Ort),
        Telefon = FeldEingabe.Geaendert(telefon, ausgangswert.Telefon),
        Email = FeldEingabe.Geaendert(email, ausgangswert.Email),
    };

    /// Einziger Speicherpfad - `FormularDialog` ruft ihn beim Klick auf "Speichern" wie beim
    /// Absenden per Eingabetaste auf, mit gemeinsamer Sperre gegen doppelte Ausloesung. Nur
    /// `ApiFehler` gefangen: Ladehelfer ist fuers Laden gedacht, nicht fuers Speichern; ein
    /// Netzwerkfehler bleibt hier als unbehandelte Ausnahme sichtbar, statt lautlos zu
    /// verschwinden.
    private async Task<bool> Speichern()
    {
        fehler = null;
        try
        {
            await Api.UpdateProfil(Aenderungen());
            Navigation.NavigateTo("/mein/profil");
            Rueckmeldung.Erfolg("Kontaktdaten gespeichert.");
            return true;
        }
        catch (ApiFehler e)
        {
            fehler = e.Message;
            return false;
        }
    }
}
