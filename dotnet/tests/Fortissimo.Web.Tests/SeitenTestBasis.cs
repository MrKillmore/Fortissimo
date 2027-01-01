using System.Reflection;
using Bunit;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Tests.Bausteine;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;

namespace Fortissimo.Web.Tests;

/// WICHTIG 6 der Abschlusspruefung: `MitgliedLayoutTests`, `NachrichtNeuTests`,
/// `PostfachTests`, `TermineTests` und `ProbenTests` trugen je eine wortgleiche
/// `NetzwerkfehlerHandler`-Klasse (vier Zeilen Code, sechs Zeilen wortgleicher Kommentar)
/// plus je einen Block `AddMudServices`/`Api` ueber `HttpClient`/`JSInterop.Mode = Loose`.
/// Genau die Testseite der Frage, die `Ladehelfer` auf der Codeseite schon beantwortet hat.
///
/// Bewusst NUR das, was alle fuenf Nutzer unveraendert brauchen (siehe Auftrag: "Braucht
/// eine von ihnen eine Sonderbehandlung, ist das ein Zeichen, dass die Basis zu weit
/// greift"). `ProfilTests` gehoert deshalb ausdruecklich NICHT hierher: Diese Klasse traegt
/// keine `NetzwerkfehlerHandler`-Duplizierung (kein Test dort simuliert einen
/// Verbindungsabbruch), baut stattdessen fuer jeden Testfall eine eigene, lokale
/// `BunitContext` samt `MudDialogProvider`/`Push`/`SetupModule("./push.js")` auf (siehe
/// `ProfilTests.Seite(...)`) - eine Sonderbehandlung, die hier nichts beitraegt.
public abstract class SeitenTestBasis : BunitContext
{
    /// Wirft synchron beim Senden - simuliert einen Verbindungsabbruch, keine
    /// abgeschlossene Antwort mit Fehlerstatus (die waere ein `ApiFehler`, keine
    /// `HttpRequestException`).
    protected sealed class NetzwerkfehlerHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct) =>
            throw new HttpRequestException("Verbindung fehlgeschlagen");
    }

    /// NUnit ruft alle mit `[SetUp]` markierten Methoden entlang der Vererbungskette auf,
    /// Basisklasse zuerst - eine Testklasse mit eigenem `[SetUp]` bekommt diesen Block also
    /// zusaetzlich, nicht ersatzweise.
    ///
    /// KLEIN 5 der Abschlusspruefung: `Rueckmeldung`, der `ISpaltenspeicher`-Fake und
    /// `Dateien` standen wortgleich in bis zu 14 Testklassen, obwohl `Program.cs` alle drei
    /// ohnehin registriert - hier einmal als Vorgabe. `ISpaltenspeicher` bleibt
    /// ueberschreibbar: Registriert eine Testklasse in ihrem eigenen `[SetUp]` noch einmal
    /// `AddSingleton&lt;ISpaltenspeicher&gt;`, gewinnt bei der Aufloesung die zuletzt
    /// hinzugefuegte Registrierung, wie bei .NET DI ueblich. Keine der bestehenden
    /// Testklassen sichert eine Abwesenheit dieser drei Dienste zu (siehe Abschlussbericht) -
    /// eine zusaetzliche, ungenutzte Registrierung aendert also nichts an einer Zusicherung.
    [SetUp]
    public void BasisSetup()
    {
        Services.AddMudServices();
        Services.AddScoped<Ladeanzeige>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddScoped<Rueckmeldung>();
        Services.AddSingleton<ISpaltenspeicher>(new SpaltenspeicherFake());
        Services.AddSingleton<IReihenfolgespeicher>(new ReihenfolgespeicherFake());
        Services.AddSingleton<IListenstandspeicher>(new ListenstandspeicherFake());
        Services.AddScoped<Dateien>();
        // Seit v3.1.9: Kopfleiste und Sidebarfuss holen Versionsnummer und Vereinsname
        // ueber diesen Dienst. Er haengt an `Api` - Testklassen, die keine registrieren,
        // rendern auch keine Komponente, die ihn zieht.
        Services.AddScoped<Fortissimo.Web.Api.Vereinsangaben>();
    }

    /// Rendert die Seite zusammen mit einem echten `MudDialogProvider` **und** einem
    /// `MudPopoverProvider` im selben Renderbaum - nur so laesst sich pruefen, was ein Dialog
    /// tatsaechlich anzeigt (statt eine Attrappe des `IDialogService` zu befragen) und was in
    /// einer Klappliste steht.
    ///
    /// Der Popover-Provider ist seit Teilplan 4c dabei (Punkt (c) aus der Abschlusspruefung
    /// von 4b): MudMenu und MudAutocomplete portalen ihren Inhalt dorthin. Ohne ihn blieb
    /// jedes Aufklappmenue in bUnit leer - die Spaltenauswahl liess sich nur ueber Reflexion
    /// ausloesen (siehe SpalteEinblenden), und ein Auswahlfeld gar nicht. Mit ihm oeffnet ein
    /// echter Klick das Menue, und eine Eingabe ins Auswahlfeld fuellt die Liste mit
    /// "div.mud-list-item".
    protected IRenderedComponent<Bunit.Rendering.ContainerFragment> MitDialogen<TSeite>()
        where TSeite : IComponent =>
        Render(builder =>
        {
            builder.OpenComponent<MudPopoverProvider>(0);
            builder.CloseComponent();
            builder.OpenComponent<MudDialogProvider>(1);
            builder.CloseComponent();
            builder.OpenComponent<TSeite>(2);
            builder.CloseComponent();
        });

    /// Eine echte `Api`-Instanz ueber dem gegebenen Handler, mit derselben Basisadresse wie
    /// bisher an jeder Nutzungsstelle einzeln geschrieben.
    protected static Fortissimo.Web.Api.Api ApiMit(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://test.local/api/") });

    /// KLEIN 5 der Abschlusspruefung: Von `AusruestungTests` hierher gehoben, damit 4c bis
    /// 4e das Einblenden einer verborgenen Spalte nicht je neu erfinden.
    ///
    /// Seit Teilplan 4c rendert `MitDialogen` einen MudPopoverProvider mit - ein Klick auf
    /// "Spalten auswählen" oeffnet das Menue in diesem Testaufbau also wirklich, und die
    /// Kaestchen liessen sich anklicken. Diese Abkuerzung bleibt trotzdem: Sie ruft exakt die
    /// Methode, die MudCheckBox.ValueChanged in Tabelle.razor aufruft, ist eine Zeile statt
    /// vier und haengt nicht an MudBlazors Menue-Auszeichnung. Wer das Menue selbst pruefen
    /// will, klickt es - siehe TabelleTests.
    protected static void SpalteEinblenden<T>(IRenderedComponent<Bunit.Rendering.ContainerFragment> cut, string titel)
    {
        var tabelle = cut.FindComponent<Tabelle<T>>();
        var umschalten = typeof(Tabelle<T>).GetMethod("Umschalten", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var stateHasChanged = typeof(ComponentBase).GetMethod("StateHasChanged", BindingFlags.NonPublic | BindingFlags.Instance)!;
        // Ein echter Klick loest ueber EventCallback automatisch StateHasChanged auf der
        // Tabelle aus, sobald Umschalten fertig ist - das holt der Reflexionsaufruf hier
        // nach, sonst bliebe die Aenderung bis zum naechsten ohnehin faelligen Rendern unsichtbar.
        tabelle.InvokeAsync(async () =>
        {
            await (Task)umschalten.Invoke(tabelle.Instance, [new Spalte<T>(titel, _ => "")])!;
            stateHasChanged.Invoke(tabelle.Instance, null);
        }).Wait();
    }
}
