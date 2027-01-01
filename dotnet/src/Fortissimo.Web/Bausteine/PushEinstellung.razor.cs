using Fortissimo.Web.Api;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Bausteine;

/// An- und Abmelden von Web-Push - je Geraet, nicht je Konto: Wer Telefon und Tablet
/// nutzt, entscheidet fuer beide getrennt, deshalb kein globaler Zustand, sondern eine
/// eigene Abfrage bei jedem Laden.
public partial class PushEinstellung
{
    // Voll qualifiziert: "Api" ist zugleich der Namensraum (Fortissimo.Web.Api) und die
    // Klasse darin - im Namensraum Fortissimo.Web.Bausteine (ebenfalls unter Fortissimo.Web)
    // gewinnt der umschliessende Namensraum vor dem using, der bare Typname waere CS0118.
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private Push Push { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    /// Ob mindestens ein Geraet dieses Kontos angemeldet ist (aus dem Profil durchgereicht) -
    /// gilt zusaetzlich zu `angemeldet` (diesem Geraet) als zweite Bedingung fuer die
    /// E-Mail-Wahl, siehe .razor.
    [Parameter] public bool HatPushAbo { get; set; }

    [Parameter] public bool PerEmail { get; set; }
    [Parameter] public EventCallback<bool> PerEmailGeaendert { get; set; }

    private bool? serverBereit;
    private string? vapidSchluessel;
    private bool browserUnterstuetzt;
    private bool appleOhneApp;
    private bool angemeldet;

    /// Dieses Geraet hat ein Abo, aber auf einem alten VAPID-Schluessel: Es besteht im
    /// Browser weiter und bekommt trotzdem nie wieder eine Meldung. Ein eigener Zustand,
    /// nicht einfach `angemeldet = false` - nur so kann der Abschnitt es sagen, statt
    /// stillschweigend "aus" zu zeigen, und nur so wird beim Einschalten der tote
    /// Endpunkt beim Server mit abgeraeumt.
    private bool veraltet;

    private bool laeuft;

    /// Ein Fehlschlag beim Ermitteln des Zustands (Netzwerk, JS-Interop) soll den Abschnitt
    /// nicht kaputt machen - er zeigt sich dann einfach als "nicht eingerichtet". Die
    /// Fehlermeldung von Ladehelfer wird deshalb bewusst verworfen.
    protected override async Task OnInitializedAsync()
    {
        await Ladehelfer.Fehlermeldung(async () =>
        {
            var antwort = await Api.PushSchluessel();
            vapidSchluessel = antwort.Schluessel;
            serverBereit = antwort.Aktiv;
            if (!antwort.Aktiv) return;

            browserUnterstuetzt = await Push.Unterstuetzt();
            if (!browserUnterstuetzt) return;

            appleOhneApp = await Push.IstApple() && !await Push.AlsAppInstalliert();
            if (appleOhneApp) return;

            // Zwei Fragen, nicht eine: ob dieses Geraet ein Abo hat - und ob es noch zum
            // Schluessel des Servers gehoert. Der zweite Aufruf nur, wenn es ueberhaupt
            // eines gibt; ohne Abo gaebe es nichts zu vergleichen.
            if (await Push.BestehendesAbo() is not null)
            {
                if (await Push.AboPasstZumSchluessel(vapidSchluessel!)) angemeldet = true;
                else veraltet = true;
            }
        });
        serverBereit ??= false;
    }

    private async Task Anmelden()
    {
        if (vapidSchluessel is null) return;
        laeuft = true;
        try
        {
            // Ein Abo auf einem alten Schluessel muss auch beim Server weg. `Abonniere`
            // legt gleich darauf ein neues mit neuem Endpunkt an - der alte bliebe sonst
            // als Karteileiche stehen, und jeder Versand daran liefe ins Leere.
            if (veraltet && await Push.BestehendesAbo() is { } altes)
                await Api.PushAboKuendigen(altes.Endpoint);

            var abo = await Push.Abonniere(vapidSchluessel);
            await Api.PushAbo(abo);
            angemeldet = true;
            veraltet = false;
            Rueckmeldung.Erfolg("Dieses Gerät bekommt jetzt Meldungen.");
        }
        catch (Exception e)
        {
            // Deckt sowohl eine abgelehnte Erlaubnis (JSException aus push.js, deren
            // Nachricht hier unveraendert durchgereicht wird) als auch einen Serverfehler
            // (ApiFehler) ab - beide sind fuer den Benutzer gleich wichtig zu lesen.
            Rueckmeldung.Fehler(e.Message);
        }
        finally
        {
            laeuft = false;
        }
    }

    private async Task Abmelden()
    {
        laeuft = true;
        try
        {
            var abo = await Push.BestehendesAbo();
            if (abo is not null)
            {
                await Api.PushAboKuendigen(abo.Endpoint);
                await Push.Kuendige();
            }
            angemeldet = false;
            veraltet = false;
            Rueckmeldung.Erfolg("Dieses Gerät bekommt keine Meldungen mehr.");
        }
        catch (Exception)
        {
            // Anders als bei Anmelden() bewusst ohne die tatsaechliche Fehlermeldung.
            Rueckmeldung.Fehler("Das Gerät konnte nicht abgemeldet werden.");
        }
        finally
        {
            laeuft = false;
        }
    }
}
