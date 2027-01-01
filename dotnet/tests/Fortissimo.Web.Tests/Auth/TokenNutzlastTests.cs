using System.Text;
using System.Text.Json;
using Fortissimo.Shared;
using Fortissimo.Web.Auth;

namespace Fortissimo.Web.Tests.Auth;

public class TokenNutzlastTests
{
    /// Baut ein Token wie der TokenDienst es ausstellt - Kopf und Signatur sind hier
    /// beliebig, gelesen wird nur der mittlere Teil.
    private static string Token(object nutzlast)
    {
        static string Teil(string s) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(s)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return $"{Teil("""{"alg":"HS256"}""")}.{Teil(JsonSerializer.Serialize(nutzlast))}.unterschrift";
    }

    [Test]
    public void Liest_die_fuenf_Angaben_aus_dem_Zugangstoken()
    {
        var n = TokenNutzlast.Lies(Token(new
        {
            sub = 42, email = "lina@verein.de", role = "MITGLIED", tokenVersion = 3, mussPasswortAendern = true,
        }));

        Assert.That(n, Is.Not.Null);
        Assert.That(n!.Sub, Is.EqualTo(42));
        Assert.That(n.Email, Is.EqualTo("lina@verein.de"));
        Assert.That(n.Role, Is.EqualTo(Role.MITGLIED));
        Assert.That(n.MussPasswortAendern, Is.True);
    }

    /// Das Kennzeichen fehlt im Token, wenn kein Wechsel erzwungen ist - dann darf die
    /// Oberflaeche nicht auf die Passwortseite umleiten.
    [Test]
    public void Ohne_Kennzeichen_wird_kein_Passwortwechsel_erzwungen()
    {
        var n = TokenNutzlast.Lies(Token(new { sub = 1, email = "a@b.de", role = "ADMINISTRATOR", tokenVersion = 1 }));
        Assert.That(n!.MussPasswortAendern, Is.False);
    }

    /// Die Nutzlast ist base64url ohne Fuellzeichen. Wer sie roh an Convert.FromBase64String
    /// gibt, bekommt je nach Laenge eine FormatException - das darf nicht in den Aufrufer
    /// durchschlagen, sondern muss als "kein gueltiges Token" ankommen.
    [TestCase("kein.token")]
    [TestCase("a.b.c")]
    [TestCase("")]
    public void Unlesbare_Token_liefern_null(string token) =>
        Assert.That(TokenNutzlast.Lies(token), Is.Null);
}
