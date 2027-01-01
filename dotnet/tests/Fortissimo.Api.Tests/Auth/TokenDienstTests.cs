using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Fortissimo.Api.Auth;
using Fortissimo.Shared;
using Fortissimo.Api.Tests.Infrastruktur;

namespace Fortissimo.Api.Tests.Auth;

public class TokenDienstTests
{
    private static readonly TokenDienst Dienst = new(TestKonfiguration.Mit());
    private static readonly JwtNutzlast N = new(7, "max@example.org", Role.MITGLIED, 3, false);

    private static JsonElement Payload(string token)
    {
        var teil = token.Split('.')[1].Replace('-', '+').Replace('_', '/');
        teil = teil.PadRight(teil.Length + (4 - teil.Length % 4) % 4, '=');
        return JsonDocument.Parse(Convert.FromBase64String(teil)).RootElement;
    }

    [Test]
    public void Access_Token_traegt_die_Claims_mit_JSON_Typen_wie_NestJS()
    {
        var p = Payload(Dienst.ErzeugeAccessToken(N));
        Assert.That(p.GetProperty("sub").ValueKind, Is.EqualTo(JsonValueKind.Number), "Frontend erwartet sub als Zahl");
        Assert.That(p.GetProperty("sub").GetInt32(), Is.EqualTo(7));
        Assert.That(p.GetProperty("email").GetString(), Is.EqualTo("max@example.org"));
        Assert.That(p.GetProperty("role").GetString(), Is.EqualTo("MITGLIED"));
        Assert.That(p.GetProperty("tokenVersion").GetInt32(), Is.EqualTo(3));
        Assert.That(p.GetProperty("mussPasswortAendern").ValueKind, Is.EqualTo(JsonValueKind.False), "Boolean, kein String - sonst ist 'false' truthy");
        var laufzeit = p.GetProperty("exp").GetInt64() - p.GetProperty("iat").GetInt64();
        Assert.That(laufzeit, Is.EqualTo(15 * 60));
    }

    [Test]
    public void Refresh_Token_laeuft_30_Tage_und_wird_mit_dem_Refresh_Secret_geprueft()
    {
        var token = Dienst.ErzeugeRefreshToken(N);
        var p = Payload(token);
        Assert.That(p.GetProperty("exp").GetInt64() - p.GetProperty("iat").GetInt64(), Is.EqualTo(30 * 24 * 3600));
        Assert.That(Dienst.PruefeRefreshToken(token).Result, Is.EqualTo(N));
        Assert.That(Dienst.PruefeRefreshToken(Dienst.ErzeugeAccessToken(N)).Result, Is.Null, "Access-Token ist kein Refresh-Token");
        Assert.That(Dienst.PruefeRefreshToken("kaputt").Result, Is.Null);
    }

    /// Pinnt die Interop-Eigenschaft, auf der die Byte-Identitaet zur NestJS-Fassung
    /// beruht: die Signatur ist reines, ungepolstertes HMAC-SHA256 ueber
    /// base64url(Header) + "." + base64url(Payload) - exakt das Verfahren, das
    /// Node/jsonwebtoken auch verwendet. Kein Padding, keine abweichende Kodierung.
    [Test]
    public void Signatur_ist_Standard_HMACSHA256_ohne_Polsterung_ueber_Header_Punkt_Payload()
    {
        const string secret = "test-access-secret-mindestens-32-zeichen!!";
        var dienst = new TokenDienst(TestKonfiguration.Mit(
            ("JWT_ACCESS_SECRET", secret), ("JWT_REFRESH_SECRET", secret)));
        var token = dienst.ErzeugeAccessToken(N);
        var teile = token.Split('.');
        var erwarteteSignatur = Convert.ToBase64String(
            new HMACSHA256(Encoding.UTF8.GetBytes(secret)).ComputeHash(Encoding.ASCII.GetBytes($"{teile[0]}.{teile[1]}")))
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');
        Assert.That(teile[2], Is.EqualTo(erwarteteSignatur));
    }
}
