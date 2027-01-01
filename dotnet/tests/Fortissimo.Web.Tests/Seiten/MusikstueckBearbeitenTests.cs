using System.Reflection;
using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Musikstuecke;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class MusikstueckBearbeitenTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public MusikstueckDto Eines { get; set; } = Stueck();
        public List<(HttpMethod V, string A, string R)> Anfragen { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var rumpf = anfrage.Content is null ? "" : await anfrage.Content.ReadAsStringAsync(ct);
            Anfragen.Add((anfrage.Method, anfrage.RequestUri!.PathAndQuery, rumpf));
            var pfad = anfrage.RequestUri!.AbsolutePath;
            if (pfad.Contains("/stammdaten/notengattungen"))
                return Antwort(new List<StammdatenWertDto> { new(41, 7, "Marsch", 10, true), new(42, 7, "Choral", 20, true) });
            if (pfad.Contains("/stammdaten/vortragsarten"))
                return Antwort(new List<StammdatenWertDto> { new(52, 8, "Konzert", 10, true), new(53, 8, "Marsch", 20, true) });
            if (pfad.Contains("dateianhaenge")) return Antwort(new List<DateianhangDto>());
            if (pfad.EndsWith("musikstuecke")) return Antwort(new List<MusikstueckDto> { Eines });
            return Antwort(Eines);
        }

        private static HttpResponseMessage Antwort<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) };
    }

    /// Fixture-Regel (Punkt (a) aus 4b): **jedes** Feld traegt einen Wert, den ein nicht
    /// vorbelegtes Formular nicht haette - kein null, kein "", kein false, keine 0, und bei
    /// den beiden Auswahlfeldern nicht die erste Id der jeweiligen Liste (Genre 42 statt 41,
    /// Vortragsart 53 statt 52). Nur so faellt ein ausgefallenes Vorbelegen im Test auf.
    private static MusikstueckDto Stueck() =>
        new(7, 4711L, "Alte Kameraden", "Carl Teike", "Hans Arrangeur", "Musikverlag Nord", 42, 53,
            true, 5, 4, "4/4", "B-Dur", new DateTime(2026, 1, 2, 10, 0, 0, DateTimeKind.Utc));

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Seite(int id = 7) =>
        Render(b =>
        {
            b.OpenComponent<MudPopoverProvider>(0);
            b.CloseComponent();
            b.OpenComponent<MudDialogProvider>(1);
            b.CloseComponent();
            b.OpenComponent<MusikstueckBearbeiten>(2);
            b.AddAttribute(3, nameof(MusikstueckBearbeiten.Id), id);
            b.CloseComponent();
        });

    [Test]
    public void Das_Formular_ist_vorbelegt()
    {
        var cut = Seite();

        cut.WaitForState(() => cut.FindAll("form.fs-musikstueck").Count == 1);
        Assert.That(cut.Find("input[name=titel]").GetAttribute("value"), Is.EqualTo("Alte Kameraden"));
        Assert.That(cut.Find("input[name=komponist]").GetAttribute("value"), Is.EqualTo("Carl Teike"));
        Assert.That(cut.Find("input[name=taktart]").GetAttribute("value"), Is.EqualTo("4/4"));
        cut.WaitForState(() => cut.Find("input[name=vortragsart]").GetAttribute("value") == "Marsch");
        Assert.That(cut.Find("input[name=genre]").GetAttribute("value"), Is.EqualTo("Choral"));
    }

    /// Der Kern der Fixture-Regel: Nur das geaenderte Feld geht hinaus - und die
    /// Does.Not.Contain-Zeilen treffen Felder, die die Fixture GESETZT hat. Faellt das
    /// Vorbelegen aus, gehen sie als null mit und der Test wird rot.
    [Test]
    public void Nur_das_geaenderte_Feld_geht_hinaus()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-musikstueck").Count == 1);
        cut.WaitForState(() => cut.Find("input[name=vortragsart]").GetAttribute("value") == "Marsch");

        cut.Find("input[name=verlag]").Change("Musikverlag Nordwest");
        cut.Find("form.fs-musikstueck").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Patch));
        var patch = handler.Anfragen.Last(a => a.V == HttpMethod.Patch);
        Assert.That(patch.A, Is.EqualTo("/api/musikstuecke/7"));
        Assert.That(patch.R, Does.Contain("\"verlag\":\"Musikverlag Nordwest\""));
        Assert.That(patch.R, Does.Not.Contain("titel"), "Der unveraenderte Titel darf nicht mitgehen.");
        Assert.That(patch.R, Does.Not.Contain("komponist"), "Der unveraenderte Komponist darf nicht mitgehen.");
        Assert.That(patch.R, Does.Not.Contain("genreId"), "Das unveraenderte Genre darf nicht mitgehen.");
        Assert.That(patch.R, Does.Not.Contain("vortragsartId"), "Die unveraenderte Vortragsart darf nicht mitgehen.");
        Assert.That(patch.R, Does.Not.Contain("repertoire"), "Das unveraenderte Repertoire-Kennzeichen darf nicht mitgehen.");
        Assert.That(patch.R, Does.Not.Contain("schwierigkeitsgrad"), "Der unveraenderte Schwierigkeitsgrad darf nicht mitgehen.");
        Assert.That(patch.R, Does.Not.Contain("dauerMinuten"), "Die unveraenderte Dauer darf nicht mitgehen.");
        Assert.That(patch.R, Does.Not.Contain("taktart"));
        Assert.That(patch.R, Does.Not.Contain("tonart"));
    }

    /// Befund B5 der Nachpruefung des Mitgliedermoduls, dort als Muster des ganzen
    /// Teilplans erkannt - siehe die gleichnamigen Tests in KundeBearbeitenTests und
    /// MitgliedBearbeitenTests.
    [Test]
    public void Nach_dem_Speichern_meldet_es_sich_und_bleibt_stehen()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-musikstueck").Count == 1);

        cut.Find("input[name=arrangeur]").Change("Neuer Arrangeur");
        cut.Find("form.fs-musikstueck").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Patch));
        var snackbar = Services.GetRequiredService<ISnackbar>();
        cut.WaitForState(() => snackbar.ShownSnackbars.Any());
        Assert.Multiple(() =>
        {
            Assert.That(snackbar.ShownSnackbars.Select(s => s.Message?.ToString()),
                Has.Some.EqualTo("Musikstück gespeichert."));
            // **Kein Sprung in die Liste** (Nutzer am 2026-09-19: "das Speichern sollte
                // einen nicht direkt dorthin zurueckfuehren"). Wer weiterarbeiten will,
                // bleibt stehen; zurueck fuehrt der Pfeil oben im Formular.
                Assert.That(Services.GetRequiredService<NavigationManager>().Uri,
                    Does.Not.EndWith("/musikstuecke"));
        });
    }

    [Test]
    public void Ein_geleertes_Feld_geht_als_ausdrueckliches_null_hinaus()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-musikstueck").Count == 1);

        cut.Find("input[name=arrangeur]").Change("");
        cut.Find("form.fs-musikstueck").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Patch));
        Assert.That(handler.Anfragen.Last(a => a.V == HttpMethod.Patch).R, Does.Contain("\"arrangeur\":null"));
    }

    [Test]
    public void Ein_unsinniger_Schwierigkeitsgrad_wird_gemeldet_statt_verschickt()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-musikstueck").Count == 1);

        cut.Find("input[name=schwierigkeitsgrad]").Change("12");
        cut.Find("form.fs-musikstueck").Submit();

        cut.WaitForState(() => cut.Markup.Contains("Der Schwierigkeitsgrad muss eine Zahl zwischen 1 und 9 sein."));
        Assert.That(handler.Anfragen.Any(a => a.V == HttpMethod.Patch), Is.False);
    }

    /// Befund B2 der Nachpruefung: Gemessen ging bei geleertem Titel ein
    /// `PATCH {"titel":null}` hinaus - `Required="true"` zeichnet nur den Stern, es gibt
    /// weder `MudForm` noch `DataAnnotationsValidator`, also validiert `EditForm` nichts.
    /// Wie in der Vorlage (`disabled={!titel}`) bleibt der Knopf jetzt gesperrt.
    ///
    /// Die Zaehlung am Ende statt einer Zusicherung unmittelbar nach dem ersten Submit: Ein
    /// faelschlich abgeschicktes PATCH liefe asynchron und waere gleich danach womoeglich
    /// noch gar nicht angekommen - genau ein PATCH belegt es zuverlaessig.
    [Test]
    public void Ein_geleerter_Titel_sperrt_das_Speichern()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-musikstueck").Count == 1);
        Assert.That(cut.Find("form.fs-musikstueck button[type=submit]").HasAttribute("disabled"), Is.False,
            "Mit gefuelltem Titel ist der Knopf klickbar.");

        cut.Find("input[name=titel]").Change("   ");

        cut.WaitForState(() => cut.Find("form.fs-musikstueck button[type=submit]").HasAttribute("disabled"));
        cut.Find("form.fs-musikstueck").Submit();

        cut.Find("input[name=titel]").Change("Fliegermarsch");

        cut.WaitForState(() => !cut.Find("form.fs-musikstueck button[type=submit]").HasAttribute("disabled"));
        cut.Find("form.fs-musikstueck").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Patch));
        Assert.Multiple(() =>
        {
            Assert.That(handler.Anfragen.Count(a => a.V == HttpMethod.Patch), Is.EqualTo(1),
                "Der Versuch bei gesperrtem Knopf darf nichts verschickt haben.");
            Assert.That(handler.Anfragen.Last(a => a.V == HttpMethod.Patch).R,
                Does.Contain("\"titel\":\"Fliegermarsch\""));
        });
    }

    /// Befund B5 der Nachpruefung: `OnParametersSet` belegte die elf Formularfelder bei
    /// JEDEM Parametersatz neu - und Blazor ruft `SetParametersAsync` jedes Mal, wenn die
    /// Elternkomponente neu rendert, auch wenn `Stueck` unveraendert dieselbe Instanz ist.
    /// Gemessen war der getippte Titel nach einem Neurendern der Seite weg.
    ///
    /// Auf DIESER Seite gibt es heute keinen Ausloeser dafuer (Dateiliste und Blaettern
    /// rendern nur sich selbst, die Dialoge haengen am MudDialogProvider) - deshalb wird das
    /// Neurendern hier von Hand angestossen. Auf den Detailseiten mit Reitern und
    /// Unterlisten passiert es von selbst, sobald unten eine Zuordnung hinzukommt.
    /// `StateHasChanged` per Reflexion, NICHT `IRenderedComponent.Render()`: Letzteres ruft
    /// `SetParametersAsync` auf der Seite selbst, damit `OnParametersSetAsync` und damit ein
    /// erneutes `Api.Musikstueck(Id)` - der Datensatz waere dann tatsaechlich ein neuer, und
    /// die Vorbelegung muesste greifen. Geprueft werden soll der andere Fall: die Seite
    /// rendert neu, `Stueck` bleibt dieselbe Instanz.
    private static void NeuRendern(IRenderedComponent<MusikstueckBearbeiten> seite)
    {
        var stateHasChanged = typeof(ComponentBase)
            .GetMethod("StateHasChanged", BindingFlags.NonPublic | BindingFlags.Instance)!;
        seite.InvokeAsync(() => stateHasChanged.Invoke(seite.Instance, null)).Wait();
    }

    [Test]
    public void Ein_Neurendern_der_Seite_ueberschreibt_die_Eingabe_nicht()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-musikstueck").Count == 1);

        cut.Find("input[name=titel]").Change("Mein neuer Titel");
        NeuRendern(cut.FindComponent<MusikstueckBearbeiten>());

        Assert.That(cut.Find("input[name=titel]").GetAttribute("value"), Is.EqualTo("Mein neuer Titel"),
            "Ein Neurendern der Elternseite darf keine halbfertige Eingabe zurueckwerfen.");
    }
}
