using System.Security.Cryptography;

namespace Fortissimo.Web.Common;

/// Erzeugt ein Passwort aus 16 Zeichen in vier durch Bindestriche getrennten Gruppen,
/// z. B. `k7mp-Rt4w-9xQz-bn3H`.
///
/// Das Alphabet enthaelt keine verwechselbaren Zeichen (kein 0/O, kein 1/l/I) und keine
/// Sonderzeichen, weil ein Administrator dieses Passwort muendlich weitergeben muss.
/// 16 Zeichen aus 57 ergeben rund 93 Bit Entropie.
public static class Passwortgenerator
{
    private const string Alphabet = "abcdefghijkmnopqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    /// `RandomNumberGenerator.GetInt32` statt `Random`: Der Wert wird zum Zugang eines
    /// fremden Kontos, und `Random` ist vorhersagbar. GetInt32 verteilt zudem gleich,
    /// ohne die Verzerrung eines Modulo auf die Alphabetlaenge.
    public static string Erzeuge()
    {
        var zeichen = new char[16];
        for (var i = 0; i < zeichen.Length; i++)
            zeichen[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return string.Join('-', Enumerable.Range(0, 4).Select(g => new string(zeichen, g * 4, 4)));
    }
}
