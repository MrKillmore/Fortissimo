namespace Fortissimo.Web.Bausteine;

/// <summary>Defines access to the key/value storage of the user's browser.</summary>
public interface IBrowserSpeicher
{
    /// <summary>Returns the text stored under a key.</summary>
    /// <param name="schluessel">The key of the entry.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the stored text, or <see langword="null"/> if there is none.</returns>
    ValueTask<string?> Lese(string schluessel);

    /// <summary>Stores a text under a key, replacing an existing entry.</summary>
    /// <param name="schluessel">The key of the entry.</param>
    /// <param name="wert">The text to store.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    ValueTask Schreibe(string schluessel, string wert);

    /// <summary>Removes the entry of a key, if there is one.</summary>
    /// <param name="schluessel">The key of the entry.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    ValueTask Entferne(string schluessel);
}
