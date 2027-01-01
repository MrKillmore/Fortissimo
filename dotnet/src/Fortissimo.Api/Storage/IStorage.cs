namespace Fortissimo.Api.Storage;

/// Ein einziger flacher MinIO-Bucket fuer alle Dateianhaenge; der `key` traegt die Struktur.
public interface IStorage
{
    Task Upload(string key, Stream inhalt, long laenge, string mimeType);

    /// Schreibt das Objekt direkt in `ziel` (z. B. `HttpResponse.Body`), ohne es
    /// zwischendurch vollstaendig im Speicher zu halten: Gleichzeitige Downloads grosser
    /// Partituren kosteten sonst hunderte Megabyte Heap.
    Task Lade(string key, Stream ziel);

    Task Loesche(string key);
}
