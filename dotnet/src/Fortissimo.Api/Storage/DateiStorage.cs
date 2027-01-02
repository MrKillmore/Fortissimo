namespace Fortissimo.Api.Storage;

/// <summary>Provides attachment storage as plain files in one folder, one file per key.</summary>
/// <param name="ordner">The folder that holds the files; it is created if needed.</param>
public sealed class DateiStorage(string ordner) : IStorage
{
    /// <summary>The prefix of files that are still being written.</summary>
    private const string TemporaerPraefix = ".tmp-";

    /// <inheritdoc/>
    /// <remarks>The file becomes visible only once it is complete.</remarks>
    /// <exception cref="UnvollstaendigeDateiException">The content has a different length than stated.</exception>
    public async Task Upload(string key, Stream inhalt, long laenge, string mimeType)
    {
        var ziel = Pfad(key);
        Directory.CreateDirectory(ordner);
        var temporaer = Path.Combine(ordner, TemporaerPraefix + Guid.NewGuid().ToString("N"));
        try
        {
            await using (var datei = File.Create(temporaer))
            {
                await inhalt.CopyToAsync(datei);
                if (datei.Length != laenge)
                    throw new UnvollstaendigeDateiException(datei.Length, laenge);
                datei.Flush(flushToDisk: true);
            }
            File.Move(temporaer, ziel, overwrite: true);
        }
        finally
        {
            File.Delete(temporaer);
        }
    }

    /// <inheritdoc/>
    public async Task Lade(string key, Stream ziel)
    {
        await using var datei = File.OpenRead(Pfad(key));
        await datei.CopyToAsync(ziel);
    }

    /// <inheritdoc/>
    public Task Loesche(string key)
    {
        var pfad = Pfad(key);
        if (File.Exists(pfad)) File.Delete(pfad);
        return Task.CompletedTask;
    }

    /// <summary>Verifies that files can be created in the folder, so that a wrong owner shows at start.</summary>
    /// <exception cref="InvalidOperationException">The folder cannot be written to.</exception>
    public void PruefeSchreibrecht()
    {
        var probe = Path.Combine(ordner, TemporaerPraefix + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(ordner);
            File.Create(probe).Dispose();
            File.Delete(probe);
        }
        catch (UnauthorizedAccessException fehler)
        {
            throw new InvalidOperationException(
                $"In {ordner} kann nicht geschrieben werden. Das Backend läuft als Benutzer \"app\"; " +
                "bei einer bestehenden Installation einmalig ausführen: " +
                $"docker compose run --rm --no-deps --user root --entrypoint chown backend -R app:app {ordner}", fehler);
        }
    }

    /// <summary>Returns the path of a key and refuses keys that would leave the folder.</summary>
    /// <param name="key">The key of the object.</param>
    /// <returns>The full path of the file.</returns>
    /// <exception cref="ArgumentException"><paramref name="key"/> is not a plain file name.</exception>
    private string Pfad(string key) =>
        key is "" or "." or ".." || key.IndexOfAny(['/', '\0']) >= 0
            ? throw new ArgumentException("Ungültiger Dateischlüssel", nameof(key))
            : Path.Combine(ordner, key);
}
