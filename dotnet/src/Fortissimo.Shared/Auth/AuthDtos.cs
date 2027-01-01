using System.ComponentModel.DataAnnotations;

namespace Fortissimo.Shared.Auth;

public sealed class LoginDto
{
    [Required(ErrorMessage = "E-Mail-Adresse ist erforderlich")]
    [EmailAddress(ErrorMessage = "E-Mail-Adresse ist ungültig")]
    public string Email { get; set; } = null!;

    [Required(ErrorMessage = "Passwort ist erforderlich")]
    [MinLength(8, ErrorMessage = "Passwort muss mindestens 8 Zeichen lang sein")]
    public string Password { get; set; } = null!;
}

public sealed class RefreshDto
{
    [Required(ErrorMessage = "Refresh-Token ist erforderlich")]
    public string RefreshToken { get; set; } = null!;
}

public sealed class PasswortAendernDto
{
    [Required(ErrorMessage = "Aktuelles Passwort ist erforderlich")]
    public string AktuellesPasswort { get; set; } = null!;

    [Required(ErrorMessage = "Neues Passwort ist erforderlich")]
    [MinLength(12, ErrorMessage = "Neues Passwort muss mindestens 12 Zeichen lang sein")]
    public string NeuesPasswort { get; set; } = null!;
}

public sealed class PasswortVergessenDto
{
    [Required(ErrorMessage = "E-Mail-Adresse ist erforderlich")]
    [EmailAddress(ErrorMessage = "E-Mail-Adresse ist ungültig")]
    public string Email { get; set; } = null!;
}

public sealed class PasswortZuruecksetzenDto
{
    [Required(ErrorMessage = "Token ist erforderlich")]
    public string Token { get; set; } = null!;

    [Required(ErrorMessage = "Neues Passwort ist erforderlich")]
    [MinLength(12, ErrorMessage = "Neues Passwort muss mindestens 12 Zeichen lang sein")]
    public string NeuesPasswort { get; set; } = null!;
}

public sealed record TokenPaar(string AccessToken, string RefreshToken);

public sealed record AccessTokenAntwort(string AccessToken);

public sealed record MeldungAntwort(string Meldung);
