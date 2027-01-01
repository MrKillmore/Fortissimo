using System.ComponentModel.DataAnnotations;
using Fortissimo.Shared.Json;

namespace Fortissimo.Shared.Users;

public sealed class CreateUserDto
{
    [Required(ErrorMessage = "E-Mail-Adresse ist erforderlich")]
    [EmailAddress(ErrorMessage = "E-Mail-Adresse ist ungültig")]
    public string Email { get; set; } = null!;

    [Required(ErrorMessage = "Passwort ist erforderlich")]
    [MinLength(12, ErrorMessage = "Passwort muss mindestens 12 Zeichen lang sein")]
    public string Passwort { get; set; } = null!;

    // Nullable, nicht "Role Role": ein nicht-nullbares Enum bekommt beim Fehlen des
    // JSON-Schluessels stillschweigend seinen Default-Wert (ADMINISTRATOR = 0) statt
    // einen Bindungsfehler auszuloesen - [Required] liefe damit ins Leere, und ein
    // Aufruf ohne "role" wuerde unbemerkt ein aktives Administratorkonto anlegen.
    [Required(ErrorMessage = "Rolle ist erforderlich")]
    public Role? Role { get; set; }

    public int? MitgliedId { get; set; }

    /// Ob die Person eine Mail mit einem Einladungslink bekommt, über den sie ihr Passwort
    /// selbst vergibt. Standard `false`, obwohl die Oberfläche den Haken gesetzt anbietet:
    /// Ein Aufruf, der das Feld gar nicht kennt, soll keine Post auslösen - ungewollter
    /// Versand ist schlechter als ein ausgebliebener, denn zurückholen lässt er sich nicht.
    public bool EinladungSenden { get; set; }
}

/// PATCH-DTO auf `Feld&lt;T&gt;`-Basis (siehe Fortissimo.Shared.Json.Feld): ein nicht
/// gesetztes Feld bleibt unangetastet, ein explizit auf `null` gesetztes Feld loescht
/// (nur bei MitgliedId sinnvoll - Email/Role/Aktiv koennen fachlich nicht auf null
/// gesetzt werden, siehe FeldEmailAttribute und UsersService).
public sealed class UpdateUserDto
{
    [FeldEmail]
    public Feld<string> Email { get; set; }

    public Feld<Role?> Role { get; set; }

    public Feld<bool?> Aktiv { get; set; }

    public Feld<int?> MitgliedId { get; set; }
}

public sealed class SetPasswordDto
{
    [Required(ErrorMessage = "Passwort ist erforderlich")]
    [MinLength(12, ErrorMessage = "Passwort muss mindestens 12 Zeichen lang sein")]
    public string Passwort { get; set; } = null!;

    /// Wie bei `CreateUserDto`: Statt das gesetzte Passwort von Hand weiterzugeben,
    /// bekommt die Person einen Link und vergibt selbst eines. Standard `false`, aus
    /// demselben Grund wie dort.
    public bool EinladungSenden { get; set; }
}

public sealed record MitgliedKurzDto(int Id, string Vorname, string Nachname);

public sealed record BenutzerDto(int Id, string Email, Role Role, bool Aktiv, bool MussPasswortAendern, int TokenVersion, DateTime CreatedAt, MitgliedKurzDto? Mitglied);
