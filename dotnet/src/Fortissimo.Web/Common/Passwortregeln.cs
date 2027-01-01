namespace Fortissimo.Web.Common;

/// Mindestlaenge fuer jedes neu gesetzte Passwort - muss zu `MinLength(12)` in den
/// Backend-DTOs passen (CreateUserDto, SetPasswordDto, PasswortAendernDto,
/// PasswortZuruecksetzenDto). An einer Stelle, damit die Oberflaeche nicht an zwei Orten
/// unterschiedlich prueft und in einen 400 der Serverpruefung laeuft.
public static class Passwortregeln
{
    public const int Mindestlaenge = 12;
}
