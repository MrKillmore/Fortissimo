using System.Security.Cryptography;

namespace Fortissimo.Api.Tests.Infrastruktur;

/// Erzeugt echte P-256-Schluesselpaare fuer Tests, die einen VAPID- oder Abo-Schluessel
/// brauchen: die WebPush-Bibliothek (`Lib.Net.Http.WebPush`) prueft den unkomprimierten
/// oeffentlichen Punkt (65 Byte) und lehnt frei erfundene Base64-Werte ab. Gemeinsam
/// genutzt von `PushDienstTests` (Task 7) und `PushControllerTests` (Task 10).
public static class VapidTestSchluessel
{
    public static (string Oeffentlich, string Privat) ErzeugeSchluesselpaar()
    {
        using var ecdh = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var p = ecdh.ExportParameters(true);
        var punkt = new byte[65];
        punkt[0] = 0x04;
        Buffer.BlockCopy(p.Q.X!, 0, punkt, 1, 32);
        Buffer.BlockCopy(p.Q.Y!, 0, punkt, 33, 32);
        return (Base64Url(punkt), Base64Url(p.D!));
    }

    public static (string P256dh, string Auth) ErzeugeAboSchluessel()
    {
        var (oeffentlich, _) = ErzeugeSchluesselpaar();
        var auth = new byte[16];
        RandomNumberGenerator.Fill(auth);
        return (oeffentlich, Base64Url(auth));
    }

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
