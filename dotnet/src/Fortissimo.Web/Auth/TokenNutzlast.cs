using System.Text.Json;
using Fortissimo.Shared;

namespace Fortissimo.Web.Auth;

/// Was die Oberflaeche aus dem Zugangstoken braucht - von Hand gelesen, ohne Pruefung der
/// Unterschrift: die geschieht nur am Server. Die Angaben taugen daher fuer Anzeige und
/// Wegfuehrung, nie als Nachweis einer Berechtigung.
public sealed record TokenNutzlast(int Sub, string Email, Role Role, bool MussPasswortAendern)
{
    public static TokenNutzlast? Lies(string? token)
    {
        if (token is null) return null;
        var teile = token.Split('.');
        if (teile.Length != 3) return null;
        try
        {
            using var dokument = JsonDocument.Parse(VonBase64Url(teile[1]));
            var wurzel = dokument.RootElement;
            if (!wurzel.TryGetProperty("email", out var email) || email.ValueKind != JsonValueKind.String) return null;
            if (!wurzel.TryGetProperty("role", out var rolle) || !Enum.TryParse<Role>(rolle.GetString(), out var r)) return null;
            if (!wurzel.TryGetProperty("sub", out var sub) || !sub.TryGetInt32(out var id)) return null;
            var wechsel = wurzel.TryGetProperty("mussPasswortAendern", out var w) && w.ValueKind == JsonValueKind.True;
            return new TokenNutzlast(id, email.GetString()!, r, wechsel);
        }
        catch (Exception e) when (e is FormatException or JsonException)
        {
            return null;
        }
    }

    /// base64url ersetzt + und / durch - und _ und laesst die Fuellzeichen weg. Beides
    /// muss zurueckgedreht werden, sonst wirft Convert.FromBase64String.
    private static byte[] VonBase64Url(string wert)
    {
        var gewoehnlich = wert.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(gewoehnlich.PadRight((gewoehnlich.Length + 3) / 4 * 4, '='));
    }
}
