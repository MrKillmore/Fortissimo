using Fortissimo.Shared;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Shared.Nachrichten;
using Fortissimo.Web.Api;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class NachrichtDetail : IDisposable
{
    // Voll qualifiziert: "Api" ist zugleich Namensraum und Klasse, der umschliessende
    // Namensraum gewinnt sonst vor dem using (CS0118).
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    [Parameter] public int Id { get; set; }

    /// Abstand zwischen zwei Abfragen, solange noch etwas offen ist.
    ///
    /// **Das ist eine Testnaht, kein Einstellwert.** Der Router setzt den Parameter nie -
    /// er kennt nur {Id:int}. Er existiert, damit ein Test nicht zwei echte Sekunden
    /// wartet; ein solcher Test wuerde nicht mehr gefahren. Benannt statt versteckt.
    [Parameter] public int NachfrageMs { get; set; } = 2000;

    /// Danach wird nicht mehr nachgefragt - ein Versand, der so lange laeuft, haengt.
    /// Ebenfalls Testnaht.
    [Parameter] public int NachfrageEndeMs { get; set; } = 120_000;

    private NachrichtDto? nachricht;
    private List<MitgliedDto> mitglieder = [];
    private bool laeuft = true;
    private bool sendetErneut;
    private bool aufgegeben;
    private string? fehler;
    private string? aktionsfehler;

    /// Ein Fehler, der WAEHREND des Nachfragetakts auftritt. Eigener Traeger neben
    /// `fehler`, weil `<Ladezustand>` seinen Fehlerzweig STATT des Inhalts rendert - siehe
    /// die Begruendung an `Laden`.
    private string? taktfehler;

    /// Die zuletzt geladene Id: `OnParametersSetAsync` laeuft bei jeder Parameterzuweisung,
    /// und ein Laden je Rendervorgang waere ein Kreis.
    private int zuletztGeladen;

    /// Der laufende Nachfragetakt. `null` heisst: keiner laeuft.
    private CancellationTokenSource? takt;

    private static string Zustelltext(ZustellStatus status) => status switch
    {
        ZustellStatus.OFFEN => "offen",
        ZustellStatus.GESENDET => "zugestellt",
        ZustellStatus.FEHLGESCHLAGEN => "fehlgeschlagen",
        ZustellStatus.KEINE_ADRESSE => "keine Adresse hinterlegt",
        _ => status.ToString(),
    };

    private static string KanalText(NachrichtKanal kanal) => kanal switch
    {
        NachrichtKanal.PUSH => "Push",
        NachrichtKanal.EMAIL => "E-Mail",
        _ => kanal.ToString(),
    };

    /// "Push, E-Mail · versendet am 01.04.2026"
    private static string Kopfzeile(NachrichtDto n) =>
        $"{string.Join(", ", n.Kanaele.Select(KanalText))} · versendet am {Anzeige.Zeitpunkt(n.CreatedAt)}";

    /// Eine unbekannte Id ergibt "#42" statt einer Luecke - das Mitglied kann geloescht
    /// worden sein, die Nachricht ist trotzdem noch da.
    private string MitgliedText(int mitgliedId) =>
        mitglieder.FirstOrDefault(m => m.Id == mitgliedId) is { } m
            ? $"{m.Vorname} {m.Nachname}"
            : $"#{mitgliedId}";

    protected override async Task OnParametersSetAsync()
    {
        if (Id == zuletztGeladen) return;
        zuletztGeladen = Id;
        Abbrechen();
        aufgegeben = false;
        // Die Mitgliederliste ist eine NEBENliste: Faellt sie aus, steht "#42" statt eines
        // Namens - genau das, was die Aufloesung fuer eine unbekannte Id ohnehin tut.
        mitglieder = await Ladehelfer.Notfalls(Api.Mitglieder());
        await Laden();
        TaktStarten();
    }

    /// `still: true` heisst: **kein `Laeuft`-Zustand**. Der `<Ladezustand>` umschliesst die
    /// ganze Seite; ein Nachfragetakt, der alle zwei Sekunden `laeuft = true` setzt, liesse
    /// Kopf, Text, Empfaengerliste und Protokoll im Zweisekundentakt verschwinden und
    /// wiederkommen - unbenutzbar. **Nur der ERSTE Ladevorgang zeigt den Balken.**
    ///
    /// Das `StateHasChanged()` am lauten Zweig ist nicht schmueckend: Ohne es bliebe der
    /// Ladebalken bis zum Ende des Ladevorgangs unsichtbar, weil zwischen dem Setzen von
    /// `laeuft` und der Antwort niemand einen Rendervorgang anstoesst.
    private async Task Laden(bool still = false)
    {
        if (!still)
        {
            laeuft = true;
            StateHasChanged();
        }
        var meldung = await Ladehelfer.Fehlermeldung(async () => nachricht = await Api.Nachricht(Id));
        // **Die Fehlerseite gilt nur, solange noch NICHTS geladen ist.** `<Ladezustand>`
        // rendert seinen Fehlerzweig STATT des `ChildContent`; ein Netzwerkhuepfer oder ein
        // Neustart des Backends waehrend des Zweisekundentakts loeschte damit Betreff,
        // Kopfzeile, Fortschrittsbalken, Text, Empfaengerliste, Zustellprotokoll UND den
        // Knopf "Fehlgeschlagene erneut senden" von der Seite - bei anhaltender Stoerung
        // dauerhaft. Nach dem ersten Treffer steht der Fehler deshalb als Zeile NEBEN dem
        // stehenbleibenden Inhalt.
        fehler = nachricht is null ? meldung : null;
        taktfehler = nachricht is null ? null : meldung;
        laeuft = false;
    }

    /// Die Zahlen des Zustellprotokolls. Eine Eigenschaft und keine lokale Variable im
    /// Markup: Ein `@{ … }` im Rumpf eines `@if` ist in Razor nicht erlaubt (RZ1010).
    private Zustellzahlen Zahlen => nachricht is { } n ? Zustellzahlen.Aus(n.Zustellungen) : default;

    private int Offen => Zahlen.Offen;

    /// Kurzes Nachfragen statt einer dauerhaften Verbindung: Eine Zustellung dauert
    /// typischerweise Sekunden, ein WebSocket waere hier deutlich mehr Maschinerie als
    /// Nutzen.
    private void TaktStarten()
    {
        if (takt is not null || aufgegeben || Offen == 0) return;
        var quelle = new CancellationTokenSource();
        takt = quelle;
        _ = Nachfragen(quelle);
    }

    private async Task Nachfragen(CancellationTokenSource quelle)
    {
        var beginn = DateTime.UtcNow;
        try
        {
            while (!quelle.IsCancellationRequested)
            {
                await Task.Delay(NachfrageMs, quelle.Token);
                if (DateTime.UtcNow - beginn > TimeSpan.FromMilliseconds(NachfrageEndeMs))
                {
                    aufgegeben = true;
                    await InvokeAsync(StateHasChanged);
                    return;
                }
                // `InvokeAsync`: Der Takt laeuft auf einem fremden Thread, und jede
                // Zustandsaenderung gehoert auf den Renderer-Thread.
                // **`still: true`** - siehe den Kommentar an `Laden`.
                //
                // Das `StateHasChanged()` gehoert INS Dispatch: `InvokeAsync` stoesst fuer
                // sich genommen keinen Rendervorgang an (anders als ein Ereignishandler,
                // dem ComponentBase einen abnimmt). Ohne es holte der Takt zwar neue Zahlen,
                // aber auf dem Schirm bliebe der alte Stand stehen.
                await InvokeAsync(async () =>
                {
                    await Laden(still: true);
                    StateHasChanged();
                });
                if (Offen == 0) return;
            }
        }
        // Der Abbruch beim Verlassen der Seite ist kein Fehler.
        catch (OperationCanceledException) { }
        // Und auch sonst darf ein Takt, dessen Seite gerade verworfen wird, nicht als
        // unbeobachtete Ausnahme im Hintergrund liegenbleiben: `InvokeAsync` auf einen
        // verworfenen Renderer wirft, und dieser Lauf hat dann ohnehin nichts mehr zu tun.
        catch (Exception) { }
        finally
        {
            // Nur zuruecksetzen, wenn NOCH DIESER Takt der laufende ist - sonst loeschte ein
            // spaet zurueckkehrender alter Lauf den frisch gestarteten neuen.
            if (ReferenceEquals(takt, quelle)) takt = null;
            quelle.Dispose();
        }
    }

    private void Abbrechen()
    {
        takt?.Cancel();
        takt = null;
    }

    private async Task ErneutSenden()
    {
        sendetErneut = true;
        aktionsfehler = null;
        try
        {
            await Api.NachrichtErneutSenden(Id);
            // Die Uhr laeuft neu: Ein erneuter Versand darf nicht an der Frist des ersten
            // scheitern.
            aufgegeben = false;
            // Ebenfalls still: Die Seite steht schon da, und der Knopf sagt bereits, dass
            // etwas laeuft.
            await Laden(still: true);
            TaktStarten();
        }
        // Der Server lehnt mit 409 ab, wenn derselbe Versand noch laeuft - die Meldung
        // ("Der Versand dieser Nachricht läuft bereits") nennt, was los ist.
        catch (ApiFehler e)
        {
            aktionsfehler = e.Message;
        }
        catch (Exception)
        {
            aktionsfehler = "Der Versand konnte nicht erneut gestartet werden.";
        }
        finally
        {
            sendetErneut = false;
        }
    }

    /// Ohne das liefe der Takt weiter, nachdem der Benutzer die Seite verlassen hat - und
    /// `InvokeAsync` auf einen verworfenen Renderer wirft.
    public void Dispose() => Abbrechen();
}
