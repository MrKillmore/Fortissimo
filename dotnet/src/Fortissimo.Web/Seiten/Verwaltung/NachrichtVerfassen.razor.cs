using Fortissimo.Shared;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Shared.Nachrichten;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

/// Heisst `NachrichtVerfassen` und nicht `NachrichtNeu`: Der Name gehoert der
/// Mitglieder-Seite (`Seiten/Mein/NachrichtNeu.razor`), und diese hier tut fachlich etwas
/// anderes - Mehrfachempfaenger und Kanalwahl.
public partial class NachrichtVerfassen
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    private List<MitgliedDto> mitglieder = [];

    /// **NICHT `readonly`, und nie in place geaendert.** `MudTable<T>.SelectedItems` prueft
    /// beim Setzen Referenzgleichheit und reicht im Rueckruf **dieselbe Instanz** zurueck,
    /// die es bekommen hat. Ein `auswahl.Clear(); foreach (var m in neu) auswahl.Add(m);`
    /// leert damit die Menge, ueber die es gleich darauf laeuft - jeder Haken haette die
    /// Auswahl geloescht. Richtig ist, die Referenz **unveraendert zu uebernehmen**.
    private HashSet<MitgliedDto> auswahl = [];

    private string betreff = "";
    private string text = "";
    private bool perEmail;
    private bool sendet;
    private string? mitgliederfehler;

    /// **Hier gilt die Vollstaendigkeitsregel ausdruecklich NICHT** ("bei neuen Listen alle
    /// DTO-Felder als Zusatzspalten anbieten"), aus drei Gruenden:
    ///
    /// 1. Das hier ist **keine Liste, sondern ein Auswahlwerkzeug in einem Formular**. Die
    ///    Regel zielt auf Listenseiten, auf denen man Daten SUCHT - dafuer gibt es
    ///    `/mitglieder`. Diese Tabelle beantwortet genau eine Frage: Wer bekommt diese
    ///    Nachricht, und auf welchem Weg erreicht sie ihn?
    /// 2. Die uebrigen Felder des DTO sind **persoenliche Daten** - Geburtsdatum,
    ///    Anschrift, Telefon, Ein- und Austrittsdatum, Konfektionsgroessen. Sie gehoeren in
    ///    die Mitgliederakte, nicht in die Maske zum Verfassen einer Nachricht.
    /// 3. Register, Probenreihe und Mitgliedsstatus liegen im DTO als
    ///    **Fremdschluessel-Ids**; diese Seite laedt die drei Nachschlagewerke nicht, und
    ///    eine blanke Zahl waere schlechter als gar nichts. Die Auswahl danach erledigen
    ///    die Schnellfilter darueber (`Empfaengerfilter`) mit Namen statt Ids.
    ///
    /// Die Spaltenauswahl der `Tabelle` bleibt trotzdem sinnvoll: Wer nur Namen sehen will,
    /// blendet E-Mail und Konto aus, und der Stand haelt (`SpeicherId`).
    private static List<Spalte<MitgliedDto>> Spalten =>
    [
        new("Name", m => $"{m.Vorname} {m.Nachname}", Sortwert: m => $"{m.Nachname} {m.Vorname}"),
        new("E-Mail", m => m.Email ?? "–"),
        // Der Klartext zu dem, was der Satz unter der Liste zaehlt - "Zustand nie allein
        // ueber Farbe", und hier nicht einmal ueber eine Farbe.
        new("Konto", m => m.UserId is null ? "Nein" : "Ja",
            Sortwert: m => m.UserId is null ? 0 : 1),
    ];

    /// Der dritte Pflichtwert fuer `FormularSeite.Pflichtfelder`: Er ist `null`, solange
    /// niemand ausgewaehlt ist, und sperrt damit den Knopf. `Pflichtfeld.Fehlt` prueft auf
    /// `string.IsNullOrWhiteSpace` - eine nicht leere Zeichenkette heisst "erfuellt".
    private string? Auswahlfehlt => auswahl.Count == 0 ? null : "ok";

    private int OhneKonto => auswahl.Count(m => m.UserId is null);

    protected override async Task OnInitializedAsync()
    {
        mitgliederfehler = await Ladehelfer.Fehlermeldung(async () => mitglieder = await Api.Mitglieder());
    }

    /// Die Referenz unveraendert uebernehmen - siehe den Kommentar am Feld.
    private void AuswahlGeaendert(HashSet<MitgliedDto> neu) => auswahl = neu;

    /// Die drei Knoepfe weisen eine **neue Instanz** zu, statt die bestehende zu aendern:
    /// `MudTable` synchronisiert seine Zeilenkaestchen beim Referenzwechsel
    /// (`Context.UpdateRowCheckBoxes`).
    private void AlleWaehlen() => auswahl = [.. mitglieder];

    private void KeineWaehlen() => auswahl = [];

    /// Die Schnellfilter ERGAENZEN, sie ersetzen nicht: So lassen sich zwei Register
    /// kombinieren, und einzelne Haken bleiben von Hand abwaehlbar. Das HashSet nimmt dabei
    /// keine Id doppelt auf - `EmpfaengerMitgliedIds` traegt `[ArrayEindeutig]`, ein
    /// doppelter Empfaenger waere 400. **Die neue Instanz bleibt auch hier Pflicht** - dass
    /// eine Aenderung in place unter MudBlazor 9.9.0 zufaellig gleich aussieht, ist
    /// nirgends zugesichert.
    private void Ergaenzen(IReadOnlyList<int> ids) =>
        auswahl = [.. auswahl.Concat(mitglieder.Where(m => ids.Contains(m.Id)))];

    private async Task<bool> Senden()
    {
        if (auswahl.Count == 0) return false;
        sendet = true;
        // **Ohne dieses StateHasChanged erscheint "Wird gesendet…" nie.** `FormularSeite`
        // ist der Empfaenger des Submit-Ereignisses; beim `await` rendert SIE neu, nicht
        // diese Seite - und `SpeichernText` wird erst bei einem Rendern DIESER Seite neu
        // berechnet. Blazor zeichnet ein Ereignis nur beim ersten Anhalten und am Ende der
        // ganzen Aufgabe von selbst neu.
        StateHasChanged();
        try
        {
            // PUSH steht immer drin - das Postfach ist nicht abwaehlbar.
            var kanaele = perEmail
                ? new List<NachrichtKanal> { NachrichtKanal.PUSH, NachrichtKanal.EMAIL }
                : [NachrichtKanal.PUSH];
            var neu = await Api.NachrichtVerschicken(new CreateNachrichtDto
            {
                Betreff = betreff,
                Text = text,
                Kanaele = kanaele,
                // Nach Id sortiert, damit der Rumpf zusicherbar ist: Ein HashSet gibt seine
                // Eintraege in Einfuegereihenfolge, und die haengt davon ab, ob jemand
                // einzeln geklickt oder einen Schnellfilter genommen hat.
                EmpfaengerMitgliedIds = [.. auswahl.Select(m => m.Id).Order()],
            });
            Rueckmeldung.Erfolg("Nachricht versendet.");
            Navigation.NavigateTo($"/nachrichten/{neu.Id}");
            // `sendet` bleibt stehen: Die Seite verlaesst sich ohnehin; ein Zuruecksetzen
            // nach `NavigateTo` renderte eine Komponente neu, die verschwindet.
            return true;
        }
        catch (ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
            sendet = false;
            return false;
        }
        catch (Exception)
        {
            Rueckmeldung.Fehler("Die Nachricht konnte nicht versendet werden.");
            sendet = false;
            return false;
        }
    }
}
