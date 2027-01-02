using System.Text;
using Fortissimo.Api.Storage;
using NUnit.Framework;

namespace Fortissimo.Api.Tests.Storage;

[TestFixture]
public class DateiStorageTests
{
    private string ordner = null!;
    private DateiStorage ablage = null!;

    [SetUp]
    public void Anlegen()
    {
        ordner = Path.Combine(Path.GetTempPath(), "fortissimo-" + Guid.NewGuid());
        ablage = new DateiStorage(ordner);
    }

    [TearDown]
    public void Aufraeumen()
    {
        if (Directory.Exists(ordner)) Directory.Delete(ordner, true);
    }

    private static MemoryStream Strom(string text) => new(Encoding.UTF8.GetBytes(text));

    private async Task<string> Lies(string key)
    {
        using var ziel = new MemoryStream();
        await ablage.Lade(key, ziel);
        return Encoding.UTF8.GetString(ziel.ToArray());
    }

    [Test]
    public async Task Upload_then_load_returns_the_same_content()
    {
        await ablage.Upload("a-Märsche..pdf", Strom("Inhalt"), 6, "application/pdf");

        Assert.That(await Lies("a-Märsche..pdf"), Is.EqualTo("Inhalt"));
    }

    [Test]
    public async Task Delete_removes_the_file_and_tolerates_a_missing_one()
    {
        await ablage.Upload("a", Strom("x"), 1, "text/plain");

        await ablage.Loesche("a");
        await ablage.Loesche("a");

        Assert.That(Directory.GetFiles(ordner), Is.Empty);
    }

    [TestCase("")]
    [TestCase(".")]
    [TestCase("..")]
    [TestCase("../a")]
    [TestCase("a/b")]
    [TestCase("/etc/passwd")]
    public void Keys_that_leave_the_folder_are_rejected(string key)
    {
        Assert.ThrowsAsync<ArgumentException>(() => ablage.Upload(key, Strom("x"), 1, "text/plain"));
        Assert.ThrowsAsync<ArgumentException>(() => ablage.Lade(key, new MemoryStream()));
        Assert.ThrowsAsync<ArgumentException>(() => ablage.Loesche(key));
    }

    [Test]
    public void An_incomplete_upload_leaves_nothing_behind()
    {
        Assert.ThrowsAsync<UnvollstaendigeDateiException>(() => ablage.Upload("a", Strom("kurz"), 100, "text/plain"));

        Assert.That(Directory.GetFiles(ordner), Is.Empty);
    }

    [TestCase("Noten.pdf")]
    [TestCase("../../boese.pdf")]
    [TestCase("ordner\\datei.pdf")]
    public async Task A_generated_key_is_always_usable(string dateiname)
    {
        var key = DateiSchluessel.Erzeuge(dateiname);

        await ablage.Upload(key, Strom("x"), 1, "application/pdf");

        Assert.That(key, Does.EndWith(".pdf"));
    }

    [Test]
    public async Task A_very_long_name_is_shortened_and_keeps_its_extension()
    {
        var key = DateiSchluessel.Erzeuge(new string('ü', 300) + ".pdf");

        await ablage.Upload(key, Strom("x"), 1, "application/pdf");

        Assert.Multiple(() =>
        {
            Assert.That(Encoding.UTF8.GetByteCount(key), Is.LessThanOrEqualTo(255));
            Assert.That(key, Does.EndWith("ü.pdf"));
        });
    }

    [Test]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void A_folder_without_write_permission_is_reported_at_start()
    {
        Assume.That(Environment.IsPrivilegedProcess, Is.False);
        Directory.CreateDirectory(ordner);
        File.SetUnixFileMode(ordner, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            var fehler = Assert.Throws<InvalidOperationException>(ablage.PruefeSchreibrecht);

            Assert.That(fehler!.Message, Does.Contain("chown"));
        }
        finally
        {
            File.SetUnixFileMode(ordner, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [Test]
    public void A_writable_folder_passes_the_check_and_stays_empty()
    {
        ablage.PruefeSchreibrecht();

        Assert.That(Directory.GetFiles(ordner), Is.Empty);
    }
}
