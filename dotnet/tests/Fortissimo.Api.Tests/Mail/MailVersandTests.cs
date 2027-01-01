using System.Net.Sockets;
using Fortissimo.Api.Mail;
using Fortissimo.Api.Tests.Infrastruktur;
using Microsoft.Extensions.Logging.Abstractions;
using MimeKit;
// Namensalias noetig: der Namensraum dieser Testklasse (Fortissimo.Api.Tests.Mail)
// endet selbst auf ".Mail" und ueberdeckt beim unqualifizierten Zugriff den
// gleichnamigen Typ aus Fortissimo.Api.Mail (CS0118).
using MailNachricht = Fortissimo.Api.Mail.Mail;

namespace Fortissimo.Api.Tests.Mail;

public class MailVersandTests
{
    [Test]
    public void Baut_Nachricht_mit_festem_Absender_ReplyTo_und_Anhang()
    {
        var m = MailVersand.BaueNachricht("noreply@verein.de", new MailNachricht("max@example.org", "Hallo", "Text", "vorstand@verein.de",
            new MailAnhang("termin.ics", "BEGIN:VCALENDAR"u8.ToArray(), "text/calendar")));
        Assert.That(m.From.ToString(), Is.EqualTo("noreply@verein.de"));
        Assert.That(m.To.ToString(), Is.EqualTo("max@example.org"));
        Assert.That(m.ReplyTo.ToString(), Is.EqualTo("vorstand@verein.de"));
        Assert.That(m.Subject, Is.EqualTo("Hallo"));
        Assert.That(m.TextBody, Is.EqualTo("Text"));
        Assert.That(m.Attachments.Single(), Is.InstanceOf<MimePart>());
        Assert.That(((MimePart)m.Attachments.Single()).FileName, Is.EqualTo("termin.ics"));
    }

    [Test]
    public void Reset_Mail_enthaelt_Link_und_Vereinsname()
    {
        var m = MailVersand.BaueResetNachricht("noreply@verein.de", "Spielmannszug", "max@example.org", "http://x/passwort-zuruecksetzen?token=abc");
        Assert.That(m.Subject, Is.EqualTo("Spielmannszug: Passwort zurücksetzen"));
        Assert.That(m.TextBody, Does.Contain("http://x/passwort-zuruecksetzen?token=abc"));
        Assert.That(m.TextBody, Does.Contain("Der Link ist eine Stunde gültig"));
    }

    [Test]
    public void Werfendes_Protokoll_ueberdeckt_nicht_die_urspruengliche_SMTP_Ausnahme()
    {
        // Port 1 auf localhost: garantiert kein Listener, daher sofortige ECONNREFUSED
        // statt eines Verbindungs-Timeouts (empirisch < 20 ms).
        var konfig = TestKonfiguration.Mit(("SMTP_HOST", "127.0.0.1"), ("SMTP_PORT", "1"));
        var protokoll = new ProtokollFake { WirftBeiSchreiben = new InvalidOperationException("Protokoll kaputt") };
        var versand = new MailVersand(konfig, protokoll, NullLogger<MailVersand>.Instance);

        var ex = Assert.ThrowsAsync<SocketException>(() => versand.Sende(new MailNachricht("a@b.de", "x", "y")));
        Assert.That(ex, Is.Not.InstanceOf<InvalidOperationException>(), "die SMTP-Ausnahme muss durchkommen, nicht die des kaputten Protokolls");
    }
}
