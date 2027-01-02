using System.Text;

namespace Fortissimo.Api.Storage;

/// <summary>Provides the keys under which new attachments are stored.</summary>
public static class DateiSchluessel
{
    /// <summary>The longest file name common file systems accept, in bytes.</summary>
    private const int MaximaleBytes = 255;

    /// <summary>Creates a unique key that is a valid file name and ends like the original name.</summary>
    /// <param name="dateiname">The name of the uploaded file.</param>
    /// <returns>The new key.</returns>
    public static string Erzeuge(string dateiname)
    {
        var praefix = $"{Guid.NewGuid()}-";
        var name = dateiname.Replace('/', '_').Replace('\\', '_').Replace('\0', '_');
        // Cut from the front, so that the extension survives.
        while (Encoding.UTF8.GetByteCount(praefix + name) > MaximaleBytes)
            name = name[(char.IsHighSurrogate(name[0]) ? 2 : 1)..];
        return praefix + name;
    }
}
