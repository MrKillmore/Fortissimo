using Bunit;
using Fortissimo.Web.Bausteine;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fortissimo.Web.Tests.Bausteine;

/// Befund B2 der Handpruefung, und zugleich der Befund darin, dass es diese Klasse bis
/// hierher nicht gab: Kein Test im Projekt hat je eine Knopfbeschriftung geprueft - die
/// bestehenden Tests klicken den bestaetigenden Knopf ueber sein Verhalten
/// (`form.fs-rueckfrage`.Submit() oder `button.mud-button-filled`), nie ueber seine
/// Aufschrift. Darum blieb an allen vier Loeschrueckfragen (Datei, Instrumentenzuordnung,
/// Erziehungsberechtigter, Zusage) monatelang "SPEICHERN" stehen, ohne dass etwas rot wurde.
///
/// Die vier Stellen brauchen keine vier Tests: Sie setzen `SpeichernText` nicht selbst und
/// koennen es auch nicht - `RueckfrageDialog` verdrahtet Beschriftung und Farbe fest (siehe
/// RueckfrageDialog.razor). Was hier zugesichert ist, gilt deshalb fuer jede von ihnen.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class RueckfrageDialogTests : SeitenTestBasis
{
    /// `knopfText` ist seit Teilplan 4d/Aufgabe 4 dabei: Die Zusagenliste am Termin fragt
    /// mit "Zurücknehmen" und "Alle entfernen" zurueck, nicht mit "Löschen".
    private async Task<IRenderedComponent<MudDialogProvider>> Gezeigt(Func<Task>? tun = null,
        string? knopfText = null)
    {
        var provider = Render<MudDialogProvider>();
        var dialogService = Services.GetRequiredService<IDialogService>();

        var parameter = new DialogParameters<RueckfrageDialog>
        {
            { x => x.Frage, "Soll „probe.pdf“ wirklich gelöscht werden? Das kann nicht rückgängig gemacht werden." },
            { x => x.Tun, tun ?? (() => Task.CompletedTask) },
            { x => x.ErfolgsMeldung, "Datei gelöscht." },
        };
        if (knopfText is not null) parameter.Add(x => x.KnopfText, knopfText);

        await dialogService.ShowAsync<RueckfrageDialog>("„probe.pdf“ löschen", parameter);
        return provider;
    }

    /// Ein Knopf, der "Speichern" sagt und loescht, ist nicht dieselbe Funktion wie in der
    /// Vorlage (`AttachmentList.tsx` setzt `confirmLabel="Löschen"`).
    [Test]
    public async Task Der_bestaetigende_Knopf_heisst_Loeschen()
    {
        var provider = await Gezeigt();

        var knopf = provider.Find("form.fs-rueckfrage button[type=submit]");
        Assert.Multiple(() =>
        {
            Assert.That(knopf.TextContent.Trim(), Is.EqualTo("Löschen"));
            Assert.That(knopf.TextContent, Does.Not.Contain("Speichern"));
        });
    }

    /// `confirmVariant="destructive"` der Vorlage: Die unwiderrufliche Handlung darf nicht
    /// aussehen wie das gewoehnliche Speichern. MudBlazor schreibt die Farbe des gefuellten
    /// Knopfes in seine Klassenliste.
    [Test]
    public async Task Der_bestaetigende_Knopf_ist_als_zerstoererisch_gekennzeichnet()
    {
        var provider = await Gezeigt();

        var knopf = provider.Find("form.fs-rueckfrage button[type=submit]");
        Assert.Multiple(() =>
        {
            Assert.That(knopf.ClassList, Does.Contain("mud-button-filled-error"));
            Assert.That(knopf.ClassList, Does.Not.Contain("mud-button-filled-primary"));
        });
    }

    /// Die Gegenprobe, ohne die beide Tests oben nichts belegen: Der umbeschriftete Knopf
    /// loest weiterhin genau die uebergebene Handlung aus, und "Abbrechen" bleibt daneben.
    [Test]
    public async Task Der_umbeschriftete_Knopf_fuehrt_die_Handlung_weiterhin_aus()
    {
        var getan = 0;
        var provider = await Gezeigt(() =>
        {
            getan++;
            return Task.CompletedTask;
        });

        Assert.That(provider.FindAll("form.fs-rueckfrage button").Select(b => b.TextContent.Trim()),
            Is.EqualTo(new[] { "Abbrechen", "Löschen" }));

        provider.Find("form.fs-rueckfrage button[type=submit]").Click();

        provider.WaitForState(() => getan == 1);
        Assert.That(getan, Is.EqualTo(1));
    }

    /// Regel 14: Knopfbeschriftungen werden zugesichert. Bis zur Handpruefung von 4c hat
    /// das kein einziger Test getan - und genau dort stand vier Mal "SPEICHERN" auf einem
    /// Loeschknopf.
    [Test]
    public async Task Die_Knopfbeschriftung_laesst_sich_setzen()
    {
        var cut = await Gezeigt(knopfText: "Zurücknehmen");

        Assert.That(cut.Find("form.fs-rueckfrage button[type='submit']").TextContent.Trim(),
            Is.EqualTo("Zurücknehmen"));
    }

    /// ABWESENHEITSZUSICHERUNG der anderen Art: Ohne Angabe bleibt es bei "Löschen" - die
    /// vier bestehenden Nutzungen aus 4c aendern sich nicht. SABOTAGE PFLICHT: die Vorgabe
    /// auf "" setzen -> dieser Test muss rot werden.
    [Test]
    public async Task Ohne_Angabe_heisst_der_Knopf_weiterhin_Loeschen()
    {
        var cut = await Gezeigt();

        Assert.That(cut.Find("form.fs-rueckfrage button[type='submit']").TextContent.Trim(),
            Is.EqualTo("Löschen"));
    }
}
