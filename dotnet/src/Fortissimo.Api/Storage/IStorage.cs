namespace Fortissimo.Api.Storage;

/// <summary>Defines the flat store for the contents of all attachments, addressed by key.</summary>
public interface IStorage
{
    /// <summary>Stores the content under the given key.</summary>
    /// <param name="key">The key of the object.</param>
    /// <param name="inhalt">The content to store.</param>
    /// <param name="laenge">The number of bytes to store.</param>
    /// <param name="mimeType">The media type of the content.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    Task Upload(string key, Stream inhalt, long laenge, string mimeType);

    /// <summary>Writes the object to a stream without holding it in memory as a whole.</summary>
    /// <param name="key">The key of the object.</param>
    /// <param name="ziel">The stream to write to, for example the response body.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="FileNotFoundException">No object exists under <paramref name="key"/>.</exception>
    Task Lade(string key, Stream ziel);

    /// <summary>Removes the object; a missing object is not an error.</summary>
    /// <param name="key">The key of the object.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    Task Loesche(string key);
}
