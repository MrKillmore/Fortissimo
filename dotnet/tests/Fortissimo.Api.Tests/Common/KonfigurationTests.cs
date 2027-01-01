using Fortissimo.Api.Tests.Infrastruktur;

namespace Fortissimo.Api.Tests.Common;

public class KonfigurationTests
{
    // 32 Byte lang - liegt genau auf der Schwelle (Konfiguration.MindestSchluessellaengeBytes).
    private const string LangesSecret = "genau-zweiunddreissig-byte-lang!";
    private const string KurzesSecret = "kurzes-geheimnis-20b"; // 20 Byte

    [Test]
    public void Startet_mit_ausreichend_langen_Secrets()
    {
        Assert.That(() => TestKonfiguration.Mit(
            ("JWT_ACCESS_SECRET", LangesSecret), ("JWT_REFRESH_SECRET", LangesSecret)), Throws.Nothing);
    }

    [Test]
    public void Bricht_bei_zu_kurzem_JWT_ACCESS_SECRET_mit_deutscher_Meldung_ab()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => TestKonfiguration.Mit(
            ("JWT_ACCESS_SECRET", KurzesSecret), ("JWT_REFRESH_SECRET", LangesSecret)));
        Assert.That(ex!.Message, Does.Contain("JWT_ACCESS_SECRET"));
        Assert.That(ex.Message, Does.Contain("openssl rand -base64 32"));
    }

    [Test]
    public void Bricht_bei_zu_kurzem_JWT_REFRESH_SECRET_mit_deutscher_Meldung_ab()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => TestKonfiguration.Mit(
            ("JWT_ACCESS_SECRET", LangesSecret), ("JWT_REFRESH_SECRET", KurzesSecret)));
        Assert.That(ex!.Message, Does.Contain("JWT_REFRESH_SECRET"));
        Assert.That(ex.Message, Does.Contain("openssl rand -base64 32"));
    }

    [Test]
    public void Entfernt_einen_Schlusspunkt_Schraegstrich_von_APP_BASIS_URL()
    {
        // Review-Fund (Plan 2/Gesamtreview): eine konfigurierte "https://host/" fuehrte bei
        // Auth/AuthService.cs (das AppBasisUrl bisher ungetrimmt interpoliert hat) zu einem
        // "//" im Passwort-Reset-Link. Einmal hier normalisiert statt an jeder
        // Verwendungsstelle einzeln (siehe Erinnerungen/Texte.cs, das frueher selbst trimmte).
        var konfig = TestKonfiguration.Mit(("APP_BASIS_URL", "https://host/"));
        Assert.That(konfig.AppBasisUrl, Is.EqualTo("https://host"));
    }

    [Test]
    public void Laesst_APP_BASIS_URL_ohne_Schlusspunkt_Schraegstrich_unveraendert()
    {
        var konfig = TestKonfiguration.Mit(("APP_BASIS_URL", "https://host"));
        Assert.That(konfig.AppBasisUrl, Is.EqualTo("https://host"));
    }
}
