namespace Fortissimo.Api.Tests;

/// <summary>Guards the security headers of the reverse proxy configurations.</summary>
public class SicherheitsheaderTests
{
    /// <summary>
    /// The file preview shows a <c>blob:</c> address in a frame. Such a document inherits the policy of the page,
    /// so WebKit (Safari, iPhone, iPad) leaves the frame empty unless the application may frame itself.
    /// </summary>
    /// <param name="datei">The name of the Caddy configuration file.</param>
    [TestCase("Caddyfile")]
    [TestCase("Caddyfile.mit-demo")]
    public void Die_Anwendung_darf_sich_selbst_einbetten_sonst_bleibt_die_Vorschau_leer(string datei)
    {
        var wurzel = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (!File.Exists(Path.Combine(wurzel.FullName, "VERSION"))) wurzel = wurzel.Parent!;

        var konfiguration = File.ReadAllText(Path.Combine(wurzel.FullName, "reverse-proxy", datei));

        Assert.That(konfiguration, Does.Contain("Content-Security-Policy \"frame-ancestors 'self'\""));
    }
}
