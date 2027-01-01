using Bunit;
using Fortissimo.Web.Bausteine;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Bausteine;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class BlaetternTests : SeitenTestBasis
{
    private ReihenfolgespeicherFake speicher = null!;

    [SetUp]
    public void Setup()
    {
        speicher = new ReihenfolgespeicherFake();
        Services.AddSingleton<IReihenfolgespeicher>(speicher);
    }

    private IRenderedComponent<Blaettern> Gerendert(int aktuelle, Func<Task<IReadOnlyList<int>>>? ersatz = null) =>
        Render<Blaettern>(p =>
        {
            p.Add(b => b.SpeicherId, "mitglieder")
             .Add(b => b.AktuelleId, aktuelle)
             .Add(b => b.ZielFuer, (Func<int, string>)(id => $"/mitglieder/{id}/bearbeiten"));
            if (ersatz is not null) p.Add(b => b.Ersatz, ersatz);
        });

    [Test]
    public void Zeigt_Stelle_und_die_beiden_Nachbarn()
    {
        speicher.Stand["mitglieder"] = [7, 4, 9];

        var cut = Gerendert(4);

        cut.WaitForState(() => cut.FindAll("a").Count > 0);
        Assert.That(cut.Find("span.fs-blaettern-stand").TextContent.Trim(), Is.EqualTo("2 / 3"));
        Assert.That(cut.Find("a[aria-label='Vorheriger Eintrag']").GetAttribute("href"),
            Is.EqualTo("/mitglieder/7/bearbeiten"));
        Assert.That(cut.Find("a[aria-label='Nächster Eintrag']").GetAttribute("href"),
            Is.EqualTo("/mitglieder/9/bearbeiten"));
    }

    [Test]
    public void Am_Anfang_der_Liste_ist_nur_der_Ruecksprung_gesperrt()
    {
        speicher.Stand["mitglieder"] = [7, 4, 9];

        var cut = Gerendert(7);

        cut.WaitForState(() => cut.Markup.Contains("1 / 3"));
        Assert.That(cut.FindAll("a[aria-label='Vorheriger Eintrag']"), Is.Empty,
            "Ein gesperrter MudIconButton rendert kein <a>, sondern ein deaktiviertes <button>.");
        Assert.That(cut.Find("a[aria-label='Nächster Eintrag']").GetAttribute("href"),
            Is.EqualTo("/mitglieder/4/bearbeiten"));
    }

    [Test]
    public void Ohne_gemerkte_Liste_laedt_der_Ersatz_die_Reihenfolge_nach()
    {
        var cut = Gerendert(4, () => Task.FromResult<IReadOnlyList<int>>([7, 4, 9]));

        cut.WaitForState(() => cut.Markup.Contains("2 / 3"));
        Assert.That(cut.Find("a[aria-label='Nächster Eintrag']").GetAttribute("href"),
            Is.EqualTo("/mitglieder/9/bearbeiten"));
    }

    [Test]
    public void Ohne_Liste_und_ohne_Ersatz_bleibt_der_Baustein_stumm()
    {
        var cut = Gerendert(4);

        Assert.That(cut.Markup.Trim(), Is.Empty);
    }

    /// Der Zaehler ist die Schaerfung aus der Nachpruefung von 4c: Ohne ihn konnte dieser
    /// Test "geschluckt" nicht von "nie versucht" unterscheiden - ein `reihenfolge = null;`
    /// ohne jeden Aufruf von `Ersatz` liess ihn gruen (rot wurde stattdessen sein Nachbar
    /// `Ohne_gemerkte_Liste_laedt_der_Ersatz_die_Reihenfolge_nach`). Jetzt steht er fuer sich.
    ///
    /// SABOTAGE, gegen die er rot wird: `catch (Exception)` in
    /// `Blaettern.OnParametersSetAsync` entfernen.
    [Test]
    public void Ein_Fehler_im_Ersatz_reisst_die_Detailseite_nicht_um()
    {
        var gerufen = 0;
        var cut = Gerendert(4, () =>
        {
            gerufen++;
            throw new HttpRequestException("Verbindung fehlgeschlagen");
        });

        Assert.Multiple(() =>
        {
            Assert.That(gerufen, Is.EqualTo(1), "Der Ersatz muss versucht worden sein.");
            Assert.That(cut.Markup.Trim(), Is.Empty);
        });
    }

    [Test]
    public void Ein_Datensatz_ausserhalb_der_gemerkten_Liste_blendet_den_Baustein_aus()
    {
        speicher.Stand["mitglieder"] = [7, 4, 9];

        var cut = Gerendert(99);

        Assert.That(cut.Markup.Trim(), Is.Empty);
    }
}
