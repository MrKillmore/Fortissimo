using System.ComponentModel.DataAnnotations;

namespace Fortissimo.Shared.Push;

/// Wire-DTOs fuer den Push-Controller (Task 10). Hier schon angelegt, weil sie
/// zum selben Vertrag gehoeren wie `IPush`/`PushAboDaten` in Fortissimo.Api.
public sealed class PushAboDto
{
    [Required(ErrorMessage = "Endpoint ist erforderlich"), MinLength(1, ErrorMessage = "Endpoint ist erforderlich")] public string Endpoint { get; init; } = null!;
    [Required(ErrorMessage = "P256dh ist erforderlich"), MinLength(1, ErrorMessage = "P256dh ist erforderlich")] public string P256dh { get; init; } = null!;
    [Required(ErrorMessage = "Auth ist erforderlich"), MinLength(1, ErrorMessage = "Auth ist erforderlich")] public string Auth { get; init; } = null!;
}

public sealed class PushKuendigungDto
{
    [Required(ErrorMessage = "Endpoint ist erforderlich"), MinLength(1, ErrorMessage = "Endpoint ist erforderlich")] public string Endpoint { get; init; } = null!;
}

public sealed record PushSchluesselAntwort(string? Schluessel, bool Aktiv);
