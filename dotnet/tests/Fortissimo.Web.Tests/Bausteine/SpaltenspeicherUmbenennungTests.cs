using Fortissimo.Web.Bausteine;

namespace Fortissimo.Web.Tests.Bausteine;

/// B-17: Elf Spalten wurden auf durchgängige Benennung gebracht. Der Stand merkt sich
/// verborgene Spalten aber unter ihrem **Titel** — ohne Umschlüsselung gälte der neue Titel
/// als neue Spalte und tauchte bei jedem wieder auf, der sie ausgeblendet hatte.
///
/// Besonders ärgerlich bei `StandardVerborgen`-Spalten wie „Angelegt am": Die waren nie
/// gewollt und stünden plötzlich in der Liste.
public class SpaltenspeicherUmbenennungTests
{
    private Spaltenspeicher speicher = null!;

    [SetUp]
    public void Setup()
    {
        speicher = new Spaltenspeicher(new BrowserSpeicherFake());
    }

    /// Der Kern: Eine unter dem alten Titel verborgene Spalte bleibt verborgen.
    [Test]
    public async Task Eine_umbenannte_Spalte_bleibt_verborgen()
    {
        await speicher.Speichere("instrumententypen", new SpaltenStand(["Eignung"], [], Angepasst: true));

        var stand = await speicher.Lade("instrumententypen");

        Assert.Multiple(() =>
        {
            Assert.That(stand.Verborgen, Does.Contain("Vortragsart"), "unter dem neuen Titel verborgen");
            Assert.That(stand.Verborgen, Does.Not.Contain("Eignung"), "der alte Titel ist weg");
        });
    }

    /// Auch die eingestellte Breite wandert mit - sonst stünde die Spalte nach dem
    /// Einblenden plötzlich in der Standardbreite.
    [Test]
    public async Task Die_Spaltenbreite_wandert_mit()
    {
        await speicher.Speichere("ausruestung",
            new SpaltenStand([], new Dictionary<string, int> { ["Inv.-Nr."] = 180 }, Angepasst: true));

        var stand = await speicher.Lade("ausruestung");

        Assert.Multiple(() =>
        {
            Assert.That(stand.Breiten.GetValueOrDefault("Inventarnummer"), Is.EqualTo(180));
            Assert.That(stand.Breiten, Does.Not.ContainKey("Inv.-Nr."));
        });
    }

    /// Die Ausrüstung hat drei Umbenennungen auf einmal.
    [Test]
    public async Task Mehrere_Umbenennungen_in_derselben_Tabelle()
    {
        await speicher.Speichere("ausruestung",
            new SpaltenStand(["Inv.-Nr.", "Anschaffung", "Preis"], [], Angepasst: true));

        var stand = await speicher.Lade("ausruestung");

        Assert.That(stand.Verborgen,
            Is.EquivalentTo(new[] { "Inventarnummer", "Anschaffungsdatum", "Anschaffungspreis" }));
    }

    /// **Der Titel ist nur JE TABELLE eindeutig.** „Preis" heißt in der Terminliste
    /// weiterhin „Preis" - dort darf nichts umgeschlüsselt werden.
    [Test]
    public async Task In_einer_anderen_Tabelle_bleibt_derselbe_Titel_unberuehrt()
    {
        await speicher.Speichere("termine", new SpaltenStand(["Preis"], [], Angepasst: true));

        var stand = await speicher.Lade("termine");

        Assert.That(stand.Verborgen, Does.Contain("Preis"));
    }

    /// Ein Stand ohne den alten Titel wird nicht angefasst - auch nicht das `Angepasst`.
    [Test]
    public async Task Ein_unberuehrter_Stand_bleibt_wie_er_ist()
    {
        await speicher.Speichere("instrumententypen", new SpaltenStand(["Sortierung"], [], Angepasst: true));

        var stand = await speicher.Lade("instrumententypen");

        Assert.Multiple(() =>
        {
            Assert.That(stand.Verborgen, Is.EquivalentTo(new[] { "Sortierung" }));
            Assert.That(stand.Angepasst, Is.True);
        });
    }

    /// Wer noch nie etwas gespeichert hat, bekommt den leeren Stand - nicht `null`.
    [Test]
    public async Task Ohne_gespeicherten_Stand_kommt_der_leere()
    {
        var stand = await speicher.Lade("instrumententypen");

        Assert.Multiple(() =>
        {
            Assert.That(stand.Verborgen, Is.Empty);
            Assert.That(stand.Angepasst, Is.False);
        });
    }
}
