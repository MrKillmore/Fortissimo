namespace Fortissimo.Api.Storage;

/// <summary>Represents a file whose written size differs from the expected one.</summary>
/// <param name="geschrieben">The number of bytes written.</param>
/// <param name="erwartet">The number of bytes expected.</param>
public sealed class UnvollstaendigeDateiException(long geschrieben, long erwartet)
    : IOException($"Unvollständige Datei: {geschrieben} statt {erwartet} Byte");
