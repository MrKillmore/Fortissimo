using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Terminarten;
using Fortissimo.Shared.Termine;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class TerminNeuTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<TerminartDto> Terminarten { get; set; } =
            [Neu(3, "Probe"), Neu(8, "Straßenumzug")];

        /// Der Rumpf des POST - wortwoertlich, damit sich zusichern laesst, was NICHT
        /// darin steht.
        public string? Rumpf { get; private set; }
        public bool Gepostet { get; private set; }

        /// Gesetzt heisst: `/terminarten` faellt aus - das Formular hat dann nichts zur
        /// Auswahl anzubieten (Befund B1 der Modulpruefung der Terminliste).
        public bool TerminartenFehlen { get; set; }

        private static TerminartDto Neu(int id, string wert) => new(id, wert, 0, true, null, true, null, []);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var pfad = anfrage.RequestUri!.PathAndQuery;

            if (anfrage.Method == HttpMethod.Post && pfad.EndsWith("/termine"))
            {
                Gepostet = true;
                Rumpf = await anfrage.Content!.ReadAsStringAsync(ct);
                return new HttpResponseMessage(HttpStatusCode.Created)
                {
                    Content = JsonContent.Create(Angelegt(42), options: JsonVertrag.Optionen),
                };
            }

            if (pfad.EndsWith("/terminarten"))
                return TerminartenFehlen
                    ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
                        { Content = new StringContent(
                            """{"statusCode":500,"message":"Terminarten nicht erreichbar","error":"Internal Server Error"}""") }
                    : new HttpResponseMessage(HttpStatusCode.OK)
                        { Content = JsonContent.Create(Terminarten, options: JsonVertrag.Optionen) };

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private static TerminDto Angelegt(int id) => new(id, null, "Osterumzug",
            new DateTime(2026, 4, 5, 0, 0, 0, DateTimeKind.Utc), 8, null, null,
            Fortissimo.Shared.TerminStatus.ANGEFRAGT, false, null, null, null, null, null, null, null,
            null, null, DateTime.UnixEpoch, []);
    }

    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Seite(ApiHandler handler)
    {
        Services.AddSingleton(ApiMit(handler));
        return MitDialogen<TerminNeu>();
    }

    /// Die Terminart ist die ZWEITE der Liste (Fixture-Regel): Naehme die Seite den ersten
    /// Eintrag, ginge "terminartId":3 hinaus und diese Zusicherung waere rot.
    private static void Ausfuellen(IRenderedComponent<Bunit.Rendering.ContainerFragment> cut)
    {
        cut.Find("input[name='bezeichnung']").Change("Osterumzug");
        cut.Find("input[name='datum']").Change("05.04.2026");
        cut.Find("input[name='terminart']").Input("Straßen");
        cut.WaitForState(() => cut.FindAll("div.mud-list-item").Count > 0);
        // **Unmittelbar vor dem Klick erneut suchen**, statt das Ergebnis des `FindAll` ueber
        // den Wartepunkt hinweg zu halten: Rendert das MudAutocomplete dazwischen neu, ist
        // die Ereignisbindung des gehaltenen Elements fort, und der Klick wirft eine
        // ArgumentException aus `GetRequiredEventBindingEntry`. Genau das ist in einem von
        // rund fuenfzehn Laeufen der Modulpruefung passiert (B15) - vorsorglich, die Ursache
        // ist nicht bewiesen.
        cut.Find("div.mud-list-item").Click();
    }

    [Test]
    public void Legt_einen_Termin_an_und_geht_auf_seine_Bearbeiten_Seite()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='terminart']").Count > 0);

        Ausfuellen(cut);
        cut.Find("form.fs-termin-neu button[type='submit']").Click();
        cut.WaitForState(() => handler.Gepostet);

        var navigation = Services.GetRequiredService<NavigationManager>();
        Assert.That(navigation.Uri, Does.EndWith("/termine/42/bearbeiten"));
    }

    /// Die wichtigste Zusicherung dieser Seite, und die einzige, die den Server-Rueckfall
    /// schuetzt: `mindestbesetzung` und `preisCent` gehen als **null** hinaus, nicht als
    /// `[]` und nicht als `0`. Nur `null` ist fuer den Server von "fehlt" nicht zu
    /// unterscheiden und loest die Uebernahme von der Terminart aus
    /// (`TermineService.Create`: `dto.Mindestbesetzung ?? terminart…`,
    /// `dto.PreisCent ?? terminart.PreisvorschlagCent`). Ein `[]` naehme dem Termin seine
    /// Besetzungsvorlage - serverseitig, also unsichtbar fuer jeden anderen Test.
    ///
    /// **Auf den WERT zusichern, nicht auf die Abwesenheit** (Befund S1-1 der
    /// Vorabpruefung, nachgemessen am 2026-09-12): `JsonVertrag` setzt
    /// `DefaultIgnoreCondition = Never` ("null wird ausgegeben wie bei Prisma"), und der
    /// `ShouldSerialize`-Modifier greift nur fuer `Feld&lt;T&gt;` - `CreateTerminDto` ist kein
    /// `Feld&lt;T&gt;`-DTO. Der Rumpf lautet gemessen:
    ///   {"bezeichnung":"Osterumzug","datum":"2026-04-05T00:00:00Z","terminartId":8,
    ///    "kundeId":null,"preisCent":null,…,"mindestbesetzung":null}
    /// Ein `Does.Not.Contain("mindestbesetzung")` waere also ROT gewesen - und haette
    /// obendrein ein `"mindestbesetzung":[]` gar nicht sehen koennen. Die Fassung hier ist
    /// die schaerfere.
    /// ASCII-Zusicherungen: `Does.Contain` auf einen Umlaut im Rumpf traefe nie, JsonVertrag
    /// escapt ihn (Lehre aus 4c, Aufgabe 3).
    [Test]
    public void Der_Rumpf_schickt_Mindestbesetzung_und_Preis_als_null()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='terminart']").Count > 0);

        Ausfuellen(cut);
        cut.Find("form.fs-termin-neu button[type='submit']").Click();
        cut.WaitForState(() => handler.Gepostet);

        Assert.That(handler.Rumpf, Does.Contain("\"mindestbesetzung\":null"));
        Assert.That(handler.Rumpf, Does.Contain("\"preisCent\":null"));
        Assert.That(handler.Rumpf, Does.Contain("\"terminartId\":8"));
        Assert.That(handler.Rumpf, Does.Contain("Osterumzug"));
    }

    /// Der Kalendertag geht als UTC-Mitternacht hinaus, nicht als lokale Zeit. Ohne
    /// `Kalendertag.AusEingabe` schickte ein MudDatePicker unter Berlin
    /// "2026-04-04T22:00:00Z" - der Termin laege einen Tag zu frueh, und zwar nur fuer
    /// Benutzer ausserhalb von UTC. Der zweite Testlauf in Aufgabe 6 faehrt genau darauf.
    [Test]
    public void Das_Datum_geht_als_UTC_Mitternacht_hinaus()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='terminart']").Count > 0);

        Ausfuellen(cut);
        cut.Find("form.fs-termin-neu button[type='submit']").Click();
        cut.WaitForState(() => handler.Gepostet);

        Assert.That(handler.Rumpf, Does.Contain("2026-04-05T00:00:00Z"));
    }

    /// Der Absenden-Knopf ist gesperrt, solange ein Pflichtfeld leer ist - wie in der
    /// Vorlage (`disabled={!bezeichnung || !datum}`) und wie ueberall seit dem
    /// entschiedenen Punkt 8 von 4c. `Required="true"` allein haelt nichts auf: Es gibt
    /// keinen Validator im blanken &lt;EditForm&gt; (siehe Bausteine/Pflichtfeld.cs).
    /// **`Change`, nicht `Input`, am MudDatePicker** - und das ist gemessen (2026-09-12):
    /// Das Eingabefeld eines `MudDatePicker` mit `Editable="true"` hat einen
    /// `onchange`-, aber KEINEN `oninput`-Handler; `.Input(...)` wirft
    /// `MissingEventHandlerException`. Beim `Auswahlfeld` (MudAutocomplete) ist es genau
    /// umgekehrt. Gemessen: `Change("05.04.2026")` setzt `Date` auf den 05.04.2026, und ein
    /// gesetzter Picker traegt `value="05.04.2026"`.
    ///
    /// Die erste Zusicherung ist nicht schmueckend (Befund S1-14): Ohne sie bliebe der
    /// Knopf womoeglich aus dem falschen Grund gesperrt - naemlich weil das Datum gar nicht
    /// angekommen ist -, und die Sabotage "`bezeichnung` aus `Pflichtfelder` streichen"
    /// machte den Test nicht rot.
    [Test]
    public void Ohne_Bezeichnung_bleibt_der_Knopf_gesperrt()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='terminart']").Count > 0);

        cut.Find("input[name='datum']").Change("05.04.2026");

        // Das Datum ist wirklich angekommen - sonst prueft der Test unten nichts.
        Assert.That(cut.Find("input[name='datum']").GetAttribute("value"), Is.EqualTo("05.04.2026"));
        Assert.That(cut.Find("form.fs-termin-neu button[type='submit']").HasAttribute("disabled"), Is.True);
        Assert.That(handler.Gepostet, Is.False);
    }

    [Test]
    public void Ohne_Datum_bleibt_der_Knopf_gesperrt()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='terminart']").Count > 0);

        cut.Find("input[name='bezeichnung']").Change("Osterumzug");

        Assert.That(cut.Find("form.fs-termin-neu button[type='submit']").HasAttribute("disabled"), Is.True);
    }

    /// Die Terminart ist Pflicht, steht aber nicht in `Pflichtfelder` (das nimmt
    /// Zeichenketten). Ohne sie meldet das Formular und schickt nichts - wortgleich zur
    /// Vorlage, die dafuer eine eigene Feldmeldung setzt.
    [Test]
    public void Ohne_Terminart_meldet_das_Formular_und_schickt_nichts()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='terminart']").Count > 0);

        cut.Find("input[name='bezeichnung']").Change("Osterumzug");
        cut.Find("input[name='datum']").Change("05.04.2026");
        cut.Find("form.fs-termin-neu button[type='submit']").Click();

        cut.WaitForState(() => cut.FindAll("div.mud-alert").Count > 0);
        Assert.That(cut.Find("div.mud-alert").TextContent, Does.Contain("Terminart"));
        Assert.That(handler.Gepostet, Is.False);
    }

    /// Nur AKTIVE Terminarten stehen zur Auswahl (wortgleich zur Vorlage,
    /// `terminarten.filter((t) => t.aktiv)`). Eine abgeschaltete Terminart darf nicht neu
    /// vergeben werden.
    [Test]
    public void Eine_abgeschaltete_Terminart_steht_nicht_zur_Auswahl()
    {
        var handler = new ApiHandler
        {
            Terminarten = [new(3, "Probe", 0, true, null, true, null, []),
                           new(8, "Straßenumzug", 0, true, null, true, null, []),
                           new(11, "Beerdigung", 0, false, null, true, null, [])],
        };
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='terminart']").Count > 0);

        // Ein Leerzeichen statt der leeren Zeichenkette, und das ist gemessen (2026-09-12):
        // `.Input("")` auf ein noch nie beschriebenes MudAutocomplete oeffnet die Klappliste
        // NICHT - der Text aendert sich von "" auf "" nicht, und MudAutocomplete oeffnet das
        // Menue nur bei einer echten Textaenderung. Das Leerzeichen ist eine echte Aenderung
        // und laeuft in `Auswahlfeld.Passende` in denselben Zweig (IsNullOrWhiteSpace zeigt
        // alles), prueft also weiterhin genau die Filterung nach `Aktiv`.
        cut.Find("input[name='terminart']").Input(" ");
        cut.WaitForState(() => cut.FindAll("div.mud-list-item").Count > 0);

        var angeboten = cut.FindAll("div.mud-list-item").Select(e => e.TextContent.Trim()).ToList();
        Assert.That(angeboten, Has.Count.EqualTo(2));
        Assert.That(angeboten, Does.Not.Contain("Beerdigung"));
    }

    [Test]
    public void Eine_Servermeldung_steht_im_Formular_und_die_Seite_bleibt_stehen()
    {
        var handler = new FehlerHandler();
        Services.AddSingleton(ApiMit(handler));
        var cut = MitDialogen<TerminNeu>();
        cut.WaitForState(() => cut.FindAll("input[name='terminart']").Count > 0);

        Ausfuellen(cut);
        cut.Find("form.fs-termin-neu button[type='submit']").Click();

        cut.WaitForState(() => cut.FindAll("div.mud-alert").Count > 0);
        Assert.That(cut.Find("div.mud-alert").TextContent, Does.Contain("Terminart 8 existiert nicht"));

        var navigation = Services.GetRequiredService<NavigationManager>();
        Assert.That(navigation.Uri, Does.Not.Contain("bearbeiten"));
    }

    /// **Befund B8 der Modulpruefung** - die Befundklasse aus der Handpruefung von 4c ("Jede
    /// Löschrückfrage bestätigte man mit SPEICHERN"), wegen der es `SpeichernText` ueberhaupt
    /// gibt: gesetzt war er, zugesichert nicht. Dasselbe fuer das Ziel des Abbrechen-Knopfs.
    /// SABOTAGE: `SpeichernText="Anlegen"` auf `"Speichern"` bzw. `Zurueck="/termine"` auf
    /// `"/kaputt"` stellen -> dieser Test wird rot.
    [Test]
    public void Der_Knopf_heisst_Anlegen_und_Abbrechen_fuehrt_zur_Liste()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("input[name='terminart']").Count > 0);

        Assert.That(cut.Find("form.fs-termin-neu button[type='submit']").TextContent.Trim(), Is.EqualTo("Anlegen"));
        Assert.That(cut.FindAll("a").Single(a => a.TextContent.Contains("Abbrechen")).GetAttribute("href"),
            Is.EqualTo("/termine"));
    }

    /// **Befund B14 der Modulpruefung.** `Rueckmeldung` legt in der Snackbar ab, und
    /// `MitDialogen` rendert bewusst keinen MudSnackbarProvider - `ISnackbar.ShownSnackbars`
    /// ist deshalb der beobachtbare Ort (dieselbe Machart wie in KundeNeuTests).
    /// SABOTAGE: `Rueckmeldung.Erfolg("Termin angelegt.")` aus `Speichern` entfernen -> rot.
    [Test]
    public void Das_Anlegen_wird_zurueckgemeldet()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='terminart']").Count > 0);

        Ausfuellen(cut);
        cut.Find("form.fs-termin-neu button[type='submit']").Click();
        cut.WaitForState(() => handler.Gepostet);

        var snackbar = Services.GetRequiredService<MudBlazor.ISnackbar>();
        cut.WaitForState(() => snackbar.ShownSnackbars.Any());
        Assert.That(snackbar.ShownSnackbars.Select(s => s.Message?.ToString()), Does.Contain("Termin angelegt."));
    }

    /// **Befund B1 der Modulpruefung der Terminliste.** Bis dahin lag `Ladehelfer.Notfalls`
    /// um die Terminarten - der Helfer, dessen eigener Kommentar genau das verbietet ("nie
    /// auf ein Formular"). Gemessen stand der Benutzer dann vor einem offenen Knopf, einer
    /// leeren Klappliste und nach dem Klick vor "Bitte eine Terminart auswählen." - ohne
    /// jeden Hinweis, dass eine Liste nicht geladen werden konnte.
    /// SABOTAGE: `OnInitializedAsync` wieder auf `Ladehelfer.Notfalls(Api.Terminarten())`
    /// umstellen -> dieser Test wird rot.
    [Test]
    public void Ein_Ladefehler_der_Terminarten_wird_gemeldet()
    {
        var handler = new ApiHandler { TerminartenFehlen = true };
        var cut = Seite(handler);

        cut.WaitForState(() => cut.Markup.Contains("Terminarten nicht erreichbar"));

        // Das Formular selbst bleibt bedienbar - Datum und Bezeichnung lassen sich weiter
        // ausfuellen, nur die Terminart fehlt.
        Assert.That(cut.FindAll("form.fs-termin-neu"), Has.Count.EqualTo(1));
        // Und die Meldung steht UEBER dem Auswahlfeld, dessen Liste fehlt - nicht am Fuss
        // des Formulars, wo `fehler` die Speicherfehler zeigt.
        Assert.That(cut.Markup.IndexOf("Terminarten nicht erreichbar", StringComparison.Ordinal),
            Is.LessThan(cut.Markup.IndexOf("name=\"terminart\"", StringComparison.Ordinal)));
    }

    /// Ein Verbindungsabbruch ist kein `ApiFehler` und traegt keine Servermeldung - dann
    /// steht der allgemeine deutsche Satz da, nicht gar nichts.
    [Test]
    public void Auch_ein_Netzwerkfehler_beim_Laden_der_Terminarten_wird_gemeldet()
    {
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));
        var cut = MitDialogen<TerminNeu>();

        cut.WaitForState(() => cut.FindAll("div.mud-alert").Count > 0);
        Assert.That(cut.Find("div.mud-alert").TextContent, Does.Contain("Die Daten konnten nicht geladen werden."));
    }

    /// Die Gegenprobe: Laedt die Liste, steht keine Meldung da - sonst waere ein fest
    /// eingebauter Hinweis gruen.
    [Test]
    public void Ohne_Ladefehler_steht_keine_Meldung()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("input[name='terminart']").Count > 0);

        Assert.That(cut.FindAll("div.mud-alert"), Is.Empty);
    }

    private sealed class FehlerHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            if (anfrage.Method == HttpMethod.Post)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)
                {
                    Content = new StringContent(
                        """{"statusCode":404,"message":"Terminart 8 existiert nicht","error":"Not Found"}"""),
                });

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(
                    new List<TerminartDto> { new(3, "Probe", 0, true, null, true, null, []),
                                             new(8, "Straßenumzug", 0, true, null, true, null, []) },
                    options: JsonVertrag.Optionen),
            });
        }
    }
}
