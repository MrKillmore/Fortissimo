using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Einzelproben;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class ProbenanwesenheitTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<(HttpMethod V, string A, string R)> Anfragen { get; } = [];
        public HashSet<string> Fallen { get; } = [];
        public List<int> Anwesende { get; set; } = [];
        public EinzelprobeStatus Status { get; set; } = EinzelprobeStatus.STATTFINDEND;

        /// Ueberschreibbar fuer den Leerfall (Befund B-6): Die Seite filtert auf die
        /// Probenreihe der Einzelprobe (71), eine Liste ganz ohne Mitglied dieser Reihe
        /// laesst die Tabelle also leer.
        public List<MitgliedDto> Leute { get; set; } = Mitglieder;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage a, CancellationToken ct)
        {
            var pfad = a.RequestUri!.PathAndQuery;
            var rumpf = a.Content is null ? "" : await a.Content.ReadAsStringAsync(ct);
            Anfragen.Add((a.Method, pfad, rumpf));
            if (Fallen.Any(f => pfad.Contains(f))) throw new HttpRequestException("Verbindung fehlgeschlagen");
            if (a.Method == HttpMethod.Put) return Antwort(new { success = true });
            if (pfad.EndsWith("/anwesenheit")) return Antwort(Anwesende);
            if (pfad.StartsWith("/api/mitglieder")) return Antwort(Leute);
            // Die Aemter-Namen fuer die gleichnamige Spalte; Amt 7 ist "Ausbilder"
            // (siehe Mitglied(..., ausbilder: true)).
            if (pfad.StartsWith("/api/stammdaten/aemter"))
                return Antwort(new List<Fortissimo.Shared.Stammdaten.StammdatenWertDto>
                {
                    new(7, 11, "Ausbilder", 0, true),
                    new(8, 11, "Kassenwart", 1, true),
                });
            return Antwort(new EinzelprobeDto(55, 71,
                new DateTime(2026, 3, 12, 0, 0, 0, DateTimeKind.Utc), Status,
                "Turnhalle", null, null, new DateTime(2026, 1, 5, 8, 0, 0, DateTimeKind.Utc)));
        }

        private static HttpResponseMessage Antwort<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) };
    }

    /// Fixture-Regel: Ids ab 41 (nie 1), Probenreihe 71 bzw. 72, alle drei Namensfelder
    /// gesetzt. Drei Mitglieder in Probenreihe 71, EINES in Reihe 72 - ohne das vierte
    /// koennte die Filterung fehlen, ohne dass ein Test es merkt.
    private static readonly List<MitgliedDto> Mitglieder =
    [
        Mitglied(41, "Anna", "Meier", 71),
        Mitglied(42, "Bert", "Kolb", 71),
        Mitglied(43, "Clara", "Roth", 71, ausbilder: true),
        Mitglied(44, "Dora", "Fels", 72),
    ];

    /// `ausbilder: true` traegt jetzt das Amt 7 ("Ausbilder") ein statt des frueheren
    /// Kennzeichens - die Spalte der Seite zeigt Aemter, nicht mehr ja/nein.
    private static MitgliedDto Mitglied(int id, string vorname, string nachname, int probenreiheId,
        bool ausbilder = false) =>
        new(id, $"M{id}", 82, vorname, nachname, 92, null, null, null, null, null, null,
            3, null, null, 31, null,
            new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc), true, true, null, 42, 52, false,
            ausbilder ? [new AmtZeileDto(id, 7)] : [],
            [new ProbenreiheZeileDto(id, probenreiheId)]);

    private IRenderedComponent<Probenanwesenheit> Seite(ApiHandler handler, int id = 55)
    {
        Services.AddSingleton(ApiMit(handler));
        return Render<Probenanwesenheit>(p => p.Add(x => x.Id, id));
    }

    [Test]
    public void Der_Titel_nennt_Wochentag_und_Datum()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 3);

        // Die Vorlage zeigt hier buchstaeblich "{titel}" (gemeldeter Vorlagenfehler).
        // 12.03.2026 ist ein Donnerstag.
        Assert.That(cut.Find("h1").TextContent, Is.EqualTo("Anwesenheit – Donnerstag, 12.03.2026"));
    }

    [Test]
    public void Es_stehen_nur_die_Mitglieder_DIESER_Probenreihe_da()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 3);

        Assert.That(cut.Markup, Does.Not.Contain("Dora Fels"));
    }

    [Test]
    public void Die_bereits_Anwesenden_sind_vorbelegt()
    {
        var handler = new ApiHandler { Anwesende = [42] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 3);

        var haken = cut.FindAll("tbody tr input[type='checkbox']");
        Assert.Multiple(() =>
        {
            // `MudCheckBox` schreibt `checked=""` nur bei true (in 4c gemessen).
            Assert.That(haken[0].HasAttribute("checked"), Is.False);
            Assert.That(haken[1].HasAttribute("checked"), Is.True);
            Assert.That(haken[2].HasAttribute("checked"), Is.False);
            Assert.That(cut.Find(".fs-anwesenheitsstand").TextContent.Trim(),
                Is.EqualTo("1 von 3 anwesend"));
            // Pfadzusicherung (Regel 9): 55, nicht 1.
            Assert.That(handler.Anfragen.Any(x => x.A == "/api/einzelproben/55/anwesenheit"), Is.True);
        });
    }

    [Test]
    public void Speichern_schickt_die_ganze_Liste_als_PUT()
    {
        var handler = new ApiHandler { Anwesende = [42] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 3);

        cut.FindAll("tbody tr input[type='checkbox']")[0].Change(true);
        cut.Find("button.fs-speichern").Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Put));
        var put = handler.Anfragen.Single(x => x.V == HttpMethod.Put);
        Assert.Multiple(() =>
        {
            Assert.That(put.A, Is.EqualTo("/api/einzelproben/55/anwesenheit"));
            // Aufsteigend sortiert - deshalb ist der Rumpf ueberhaupt zusicherbar.
            Assert.That(put.R, Is.EqualTo("{\"mitgliedIds\":[41,42]}"));
        });
    }

    [Test]
    public void Ein_abgewaehlter_Haken_faellt_aus_der_Liste()
    {
        var handler = new ApiHandler { Anwesende = [41, 42] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 3);

        cut.FindAll("tbody tr input[type='checkbox']")[0].Change(false);
        cut.Find("button.fs-speichern").Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Put));
        // PUT heisst: Was nicht drin steht, war nicht da.
        Assert.That(handler.Anfragen.Single(x => x.V == HttpMethod.Put).R,
            Is.EqualTo("{\"mitgliedIds\":[42]}"));
    }

    [Test]
    public void Niemand_anwesend_schickt_eine_leere_Liste()
    {
        var handler = new ApiHandler { Anwesende = [41] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 3);

        cut.FindAll("tbody tr input[type='checkbox']")[0].Change(false);
        cut.Find("button.fs-speichern").Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Put));
        // Nicht etwa GAR NICHTS schicken: "niemand da" ist eine Aussage.
        Assert.That(handler.Anfragen.Single(x => x.V == HttpMethod.Put).R,
            Is.EqualTo("{\"mitgliedIds\":[]}"));
    }

    [Test]
    public void Nach_dem_Speichern_wird_NICHT_neu_geladen()
    {
        var handler = new ApiHandler { Anwesende = [41] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 3);
        var vorher = handler.Anfragen.Count(x => x.V == HttpMethod.Get);

        cut.Find("button.fs-speichern").Click();
        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Put));

        // Der Server antwortet mit `{ success: true }`, nicht mit der Liste - ein
        // Neuladen waere eine Anfrage, deren Ergebnis man kennt. Abwesenheitszusicherung,
        // Sabotage in Schritt 10.
        Assert.That(handler.Anfragen.Count(x => x.V == HttpMethod.Get), Is.EqualTo(vorher));
    }

    [Test]
    public void Eine_ausgefallene_Probe_wird_benannt()
    {
        var handler = new ApiHandler { Status = EinzelprobeStatus.AUSGEFALLEN };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 3);

        Assert.That(cut.Markup, Does.Contain("Diese Probe ist als ausgefallen vermerkt."));
    }

    [Test]
    public void Der_Rueckweg_fuehrt_auf_die_Probenreihe()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 3);

        // Ein echter Verweis, kein router.back() - Pfadzusicherung auf 71, nicht 1.
        Assert.That(cut.FindAll("a").Any(a => a.GetAttribute("href") == "/probenreihen/71"), Is.True);
    }

    [Test]
    public void Faellt_die_Anwesenheitsliste_aus_meldet_die_Seite_es()
    {
        var handler = new ApiHandler();
        handler.Fallen.Add("/anwesenheit");

        var cut = Seite(handler);

        // KEIN `Notfalls` (Regel 1): Stuenden alle Haken auf leer und jemand speicherte,
        // traege er jede Anwesenheit aus. Das ist die gefaehrlichste Stelle der Seite.
        cut.WaitForState(() => cut.FindAll("div[role='alert']").Count == 1);
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("div[role='alert']").TextContent,
                Does.Contain("Die Daten konnten nicht geladen werden."));
            Assert.That(cut.FindAll("button.fs-speichern"), Is.Empty);
        });
    }

    [Test]
    public void Die_Liste_blaettert_nicht()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 3);

        // `div.mud-table-pagination` bleibt auch ohne Pager im DOM, nur leer (in 4d
        // gemessen) - deshalb ueber die Knoepfe pruefen, nicht ueber das div.
        Assert.That(cut.FindAll("div.mud-table-pagination button"), Is.Empty);
    }
    /// Befund B-6 der Modulpruefung: Der Leerzweig von `Ladezustand` rendert seinen LeerText
    /// STATT des ChildContent - Speichern-Knopf und Zaehler standen darin und verschwanden
    /// mit. Die Vorlage zeigt beide in demselben Fall weiter
    /// (einzelproben/[id]/page.tsx:83-93). Abhilfe ist die ERWEITERUNG des Bausteins um
    /// `AuchWennLeer`, nicht ein zweiter Block daneben.
    [Test]
    public void Ohne_Mitglieder_bleiben_Speichern_und_Zaehler_stehen()
    {
        var handler = new ApiHandler { Leute = [Mitglied(44, "Dora", "Fels", 72)] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Dieser Probenreihe ist kein Mitglied zugeordnet."));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("tbody tr"), Is.Empty);
            Assert.That(cut.FindAll("button.fs-speichern"), Has.Count.EqualTo(1));
            Assert.That(cut.Find(".fs-anwesenheitsstand").TextContent.Trim(),
                Is.EqualTo("0 von 0 anwesend"));
        });
    }

    /// Befund B-9 der Modulpruefung: Der Zaehler ist die einzige Rueckmeldung auf einen
    /// gesetzten Haken. Ohne `role="status"` (implizit aria-live="polite") bliebe sie fuer
    /// ein Vorleseprogramm stumm.
    [Test]
    public void Der_Anwesenheitszaehler_wird_angesagt()
    {
        var cut = Seite(new ApiHandler { Anwesende = [41, 42] });
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 3);

        var stand = cut.Find(".fs-anwesenheitsstand");
        Assert.Multiple(() =>
        {
            Assert.That(stand.GetAttribute("role"), Is.EqualTo("status"));
            Assert.That(stand.TextContent.Trim(), Is.EqualTo("2 von 3 anwesend"));
        });
    }
}
