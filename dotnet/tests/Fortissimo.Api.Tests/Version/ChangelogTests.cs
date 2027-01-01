using Fortissimo.Api.Version;
using Fortissimo.Shared.Version;

namespace Fortissimo.Api.Tests.Version;

public class ChangelogTests
{
    [Test]
    public void Liest_Abschnitte_mit_Version_Datum_und_Eintraegen()
    {
        var inhalt = string.Join('\n', "# Changelog", "", "Ein Satz Fliesstext, der ueberlesen wird.", "", "## 1.1.0 – 2026-09-09", "",
            "- nachrichten: Aufbewahrung drei Monate", "- oberflaeche: Blaettern auf den Detailseiten", "", "## v1.0.0 - 2026-09-08", "* Erste Produktivversion");
        var a = Changelog.Parse(inhalt);
        Assert.That(a, Has.Count.EqualTo(2));
        Assert.That(a[0], Is.EqualTo(new ChangelogAbschnitt("1.1.0", "2026-09-09", ["nachrichten: Aufbewahrung drei Monate", "oberflaeche: Blaettern auf den Detailseiten"])));
        Assert.That(a[1], Is.EqualTo(new ChangelogAbschnitt("1.0.0", "2026-09-08", ["Erste Produktivversion"])));
    }

    [Test]
    public void Kommt_ohne_Datum_und_mit_Windows_Zeilenenden_zurecht()
    {
        Assert.That(Changelog.Parse("## 2.0.0\r\n- Eintrag\r\n"), Is.EqualTo(new[] { new ChangelogAbschnitt("2.0.0", null, ["Eintrag"]) }));
    }

    [Test]
    public void Ignoriert_Eintraege_vor_der_ersten_Ueberschrift_und_leere_Dateien()
    {
        Assert.That(Changelog.Parse("- verwaist\n"), Is.Empty);
        Assert.That(Changelog.Parse(""), Is.Empty);
    }
}
