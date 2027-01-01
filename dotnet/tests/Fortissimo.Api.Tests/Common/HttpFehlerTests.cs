using Fortissimo.Api.Common;

namespace Fortissimo.Api.Tests.Common;

public class HttpFehlerTests
{
    [Test]
    public void Ungueltig_liefert_400()
    {
        var f = HttpFehler.Ungueltig("kaputt");
        Assert.That(f.StatusCode, Is.EqualTo(400));
        Assert.That(f.Error, Is.EqualTo("Bad Request"));
        Assert.That(f.Nachricht, Is.EqualTo("kaputt"));
        Assert.That(f.Message, Is.EqualTo("kaputt")); // Exception.Message - fuer Logs, nicht fuer den Client
    }

    [Test]
    public void NichtAngemeldet_ohne_Text_liefert_401_mit_Standardtext()
    {
        var f = HttpFehler.NichtAngemeldet();
        Assert.That(f.StatusCode, Is.EqualTo(401));
        Assert.That(f.Error, Is.EqualTo("Unauthorized"));
        Assert.That(f.Nachricht, Is.EqualTo("Unauthorized"));
    }

    [Test]
    public void NichtAngemeldet_mit_Text_uebernimmt_ihn()
    {
        var f = HttpFehler.NichtAngemeldet("Token abgelaufen");
        Assert.That(f.Nachricht, Is.EqualTo("Token abgelaufen"));
    }

    [Test]
    public void Verboten_liefert_403()
    {
        var f = HttpFehler.Verboten();
        Assert.That(f.StatusCode, Is.EqualTo(403));
        Assert.That(f.Error, Is.EqualTo("Forbidden"));
        Assert.That(f.Nachricht, Is.EqualTo("Forbidden resource"));
    }

    [Test]
    public void NichtGefunden_liefert_404()
    {
        var f = HttpFehler.NichtGefunden("Mitglied nicht gefunden");
        Assert.That(f.StatusCode, Is.EqualTo(404));
        Assert.That(f.Error, Is.EqualTo("Not Found"));
        Assert.That(f.Nachricht, Is.EqualTo("Mitglied nicht gefunden"));
    }

    [Test]
    public void Konflikt_liefert_409()
    {
        var f = HttpFehler.Konflikt("existiert bereits");
        Assert.That(f.StatusCode, Is.EqualTo(409));
        Assert.That(f.Error, Is.EqualTo("Conflict"));
    }

    /// Es gibt keine `Ungueltig(string[])`-Fabrik (ungenutzt entfernt) - der Konstruktor
    /// nimmt weiterhin ein string[] direkt an, falls ein Modul mehrere Meldungen auf
    /// einmal braucht ("message ist string oder string[]").
    [Test]
    public void Konstruktor_akzeptiert_string_Array_als_Nachricht()
    {
        var f = new HttpFehler(400, new[] { "a", "b" });
        Assert.That(f.Nachricht, Is.EqualTo(new[] { "a", "b" }));
        Assert.That(f.Message, Is.EqualTo("a; b"));
    }

    [Test]
    public void Unbekannter_Statuscode_liefert_Internal_Server_Error_als_Error_Text()
    {
        var f = new HttpFehler(418, "Teekanne");
        Assert.That(f.Error, Is.EqualTo("Internal Server Error"));
    }
}
