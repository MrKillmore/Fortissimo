using Fortissimo.Api.Mail;
using Fortissimo.Api.Tests.Infrastruktur;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Api.Tests.Mail;

/// **Jede Post läuft über die Weiche.** Nicht in der Theorie, sondern in der
/// Verdrahtung des laufenden Hosts.
///
/// `MailWeicheTests` daneben prüft, was die Weiche TUT (bei `MAIL_MODUS=aus` nichts, bei
/// `umleitung` an eine feste Adresse). Diese Klasse prüft die andere Hälfte, und ohne sie
/// wäre die erste wertlos: dass der Schutz überhaupt im Weg steht. `Program.cs` sagt es
/// selbst — „Würde `MailVersand` direkt als `IMailVersand` registriert, liefe der Schutz
/// ins Leere" —, und genau das hätte kein Test bemerkt.
///
/// **Warum das jetzt zählt:** Das Demosystem geht mit öffentlich bekannten Zugangsdaten
/// online (`docs/konzept/23-demodaten.md`). Wer sich dort anmeldet, kann die
/// Kommunikationsfunktion bedienen — ohne einen abgestellten Versand wäre das ein offenes
/// Mailrelay, das sich zum Spamversand missbrauchen ließe. Der Nutzer hat am 2026-09-18
/// genau darauf hingewiesen. Die Demo setzt deshalb `MAIL_MODUS=aus`, und dass dieser
/// Schalter überhaupt greifen kann, hängt an der hier geprüften Zeile.
///
/// Die Fabrik läuft dafür mit `mailEcht: true`: Sonst steht `Fakes.Mail` davor, und die
/// Frage wäre gar nicht zu stellen.
public class MailVersandVerdrahtungTests
{
    [Test]
    public async Task Wer_IMailVersand_anfordert_bekommt_die_Weiche_und_nicht_den_Transport()
    {
        using var fabrik = await ApiFabrik.Neu("mail-verdrahtung", mailEcht: true);
        using var bereich = fabrik.Services.CreateScope();

        var versand = bereich.ServiceProvider.GetRequiredService<IMailVersand>();

        Assert.That(versand, Is.TypeOf<MailWeiche>(),
            "IMailVersand muss die MailWeiche sein - steht hier der nackte MailVersand, "
            + "greift weder MAIL_MODUS=aus noch die Umleitung, und jede Mail geht wirklich raus.");
    }
}
