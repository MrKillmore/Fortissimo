using Fortissimo.Api.Mail;
using Fortissimo.Api.Protokoll;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Protokoll;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fortissimo.Api.Tests.Mail;

/// Die Schutzschaltung vor dem Mailtransport (`Mail/MailWeiche.cs`).
///
/// **Diese Tests wiegen schwerer als ihre Groesse vermuten laesst.** Versagt die Weiche,
/// merkt es niemand am System - es merken es die Empfaenger. Der naechtliche
/// `ErinnerungenLauf` schreibt alle Mitglieder an; ein Fehler hier ist eine Rundmail
/// aus einem Testsystem, und sie laesst sich nicht zurueckholen.
public class MailWeicheTests
{
    /// Nimmt entgegen, was der Transport tatsaechlich zu sehen bekaeme.
    private sealed class TransportFake : IMailVersand
    {
        public List<Fortissimo.Api.Mail.Mail> Gesendet { get; } = [];
        public List<string> ResetsAn { get; } = [];

        public Task Sende(Fortissimo.Api.Mail.Mail mail)
        {
            Gesendet.Add(mail);
            return Task.CompletedTask;
        }

        public Task SendePasswortReset(string empfaenger, string resetLink)
        {
            ResetsAn.Add(empfaenger);
            return Task.CompletedTask;
        }
    }

    private sealed class ProtokollFake : IProtokoll
    {
        public List<string> Warnungen { get; } = [];

        public Task Info(ProtokollBereich b, string t, string? d = null, string? u = null) => Task.CompletedTask;
        public Task Warnung(ProtokollBereich b, string t, string? d = null, string? u = null)
        {
            Warnungen.Add($"{t} | {d}");
            return Task.CompletedTask;
        }
        public Task Fehler(ProtokollBereich b, string t, string? d = null, string? u = null) => Task.CompletedTask;
        public Task<List<ProtokollEintragDto>> Liste(ProtokollFilterDto f) => Task.FromResult(new List<ProtokollEintragDto>());
        public Task<BereinigungsErgebnis> Bereinige(DateTime jetzt, string? u) => throw new NotSupportedException();
    }

    private TransportFake transport = null!;
    private ProtokollFake protokoll = null!;

    [SetUp]
    public void Setup()
    {
        transport = new TransportFake();
        protokoll = new ProtokollFake();
    }

    private MailWeiche Weiche(params (string, string?)[] konfig) =>
        new(transport, TestKonfiguration.Mit(konfig), protokoll, NullLogger<MailWeiche>.Instance);

    private static Fortissimo.Api.Mail.Mail Nachricht(string an = "mitglied@example.org") =>
        new(an, "Erinnerung an den Auftritt", "Bitte gib Bescheid.");

    // -- Aus ----------------------------------------------------------------------------

    /// Nichts verlaesst den Server. Der Transport wird nicht einmal gefragt.
    [Test]
    public async Task Aus_reicht_nichts_an_den_Transport_weiter()
    {
        await Weiche(("MAIL_MODUS", "aus")).Sende(Nachricht());

        Assert.That(transport.Gesendet, Is.Empty);
    }

    /// Auch der Passwort-Reset nicht. Er geht zwar nur an den, der ihn angefordert hat -
    /// aber genau darueber bekaeme ein Mitglied Post, sobald jemand seine Adresse in das
    /// Formular tippt.
    [Test]
    public async Task Aus_haelt_auch_den_Passwort_Reset_zurueck()
    {
        await Weiche(("MAIL_MODUS", "aus")).SendePasswortReset("mitglied@example.org", "https://example.org/reset?token=x");

        Assert.That(transport.ResetsAn, Is.Empty);
    }

    /// Verworfen, aber nicht verschwiegen: Ohne den Protokolleintrag liesse sich „die
    /// Erinnerung kam nicht an" nicht von „der Versand ist abgestellt" unterscheiden.
    [Test]
    public async Task Aus_hinterlaesst_eine_Spur_im_Ereignisprotokoll()
    {
        await Weiche(("MAIL_MODUS", "aus")).Sende(Nachricht("kunde@example.org"));

        Assert.That(protokoll.Warnungen, Has.Count.EqualTo(1));
        Assert.That(protokoll.Warnungen[0], Does.Contain("kunde@example.org"));
    }

    // -- Umleitung ----------------------------------------------------------------------

    [Test]
    public async Task Umleitung_schickt_an_die_feste_Adresse_statt_an_den_Empfaenger()
    {
        await Weiche(("MAIL_MODUS", "umleitung"), ("MAIL_UMLEITUNG_AN", "ich@example.org"))
            .Sende(Nachricht("mitglied@example.org"));

        Assert.That(transport.Gesendet, Has.Count.EqualTo(1));
        Assert.That(transport.Gesendet[0].An, Is.EqualTo("ich@example.org"));
    }

    /// Der eigentliche Empfaenger muss in der Mail selbst stehen - wer sie im Postfach
    /// sieht, hat keinen Serverzugang und kaeme sonst nicht dahinter, wen sie erreicht
    /// haette.
    [Test]
    public async Task Umleitung_nennt_den_eigentlichen_Empfaenger_in_Betreff_und_Text()
    {
        await Weiche(("MAIL_MODUS", "umleitung"), ("MAIL_UMLEITUNG_AN", "ich@example.org"))
            .Sende(Nachricht("mitglied@example.org"));

        var mail = transport.Gesendet[0];
        Assert.Multiple(() =>
        {
            Assert.That(mail.Betreff, Does.Contain("mitglied@example.org"));
            Assert.That(mail.Betreff, Does.Contain("Erinnerung an den Auftritt"), "Der eigentliche Betreff bleibt lesbar.");
            Assert.That(mail.Text, Does.Contain("mitglied@example.org"));
            Assert.That(mail.Text, Does.Contain("Bitte gib Bescheid."), "Der eigentliche Text bleibt erhalten.");
        });
    }

    [Test]
    public async Task Umleitung_faengt_auch_den_Passwort_Reset()
    {
        await Weiche(("MAIL_MODUS", "umleitung"), ("MAIL_UMLEITUNG_AN", "ich@example.org"))
            .SendePasswortReset("mitglied@example.org", "https://example.org/reset?token=x");

        Assert.That(transport.ResetsAn, Is.EqualTo(new[] { "ich@example.org" }));
    }

    /// Ohne `MAIL_UMLEITUNG_AN` faellt die Weiche auf den Seed-Administrator zurueck -
    /// nicht auf eine leere Adresse, an der der Versand scheitern wuerde.
    [Test]
    public async Task Umleitung_ohne_Ziel_nimmt_den_Administrator()
    {
        await Weiche(("MAIL_MODUS", "umleitung"), ("SEED_ADMIN_EMAIL", "chef@example.org"))
            .Sende(Nachricht());

        Assert.That(transport.Gesendet[0].An, Is.EqualTo("chef@example.org"));
    }

    // -- Normal -------------------------------------------------------------------------

    /// Die Vorgabe bleibt der ungebremste Versand: Eine Installation, die niemanden
    /// erreichen soll, sagt das ausdruecklich. Andersherum waere es eine Falle - eine
    /// echte Installation verschickte stillschweigend nichts.
    [Test]
    public async Task Ohne_Angabe_geht_Post_an_den_eigentlichen_Empfaenger()
    {
        await Weiche().Sende(Nachricht("mitglied@example.org"));

        Assert.That(transport.Gesendet, Has.Count.EqualTo(1));
        Assert.That(transport.Gesendet[0].An, Is.EqualTo("mitglied@example.org"));
        Assert.That(transport.Gesendet[0].Betreff, Is.EqualTo("Erinnerung an den Auftritt"), "Unveraendert durchgereicht.");
    }

    // -- Fehlbedienung ------------------------------------------------------------------

    /// **Ein Tippfehler darf nicht in den ungebremsten Versand fuehren.** Wer „ausg"
    /// schreibt, meint „aus" - ein stiller Rueckfall auf `Normal` bewirkte das genaue
    /// Gegenteil und schickte Post an echte Empfaenger.
    [TestCase("ausg")]
    [TestCase("off")]
    [TestCase("umleiten")]
    public void Ein_unbekannter_Modus_laesst_das_Backend_gar_nicht_erst_starten(string wert)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => TestKonfiguration.Mit(("MAIL_MODUS", wert)));
        Assert.That(ex!.Message, Does.Contain("MAIL_MODUS"));
    }

    /// Gross- und Kleinschreibung darf nicht entscheiden, ob Post rausgeht.
    [TestCase("AUS")]
    [TestCase("Aus")]
    [TestCase("aus")]
    public async Task Der_Modus_wird_unabhaengig_von_der_Schreibweise_erkannt(string wert)
    {
        await Weiche(("MAIL_MODUS", wert)).Sende(Nachricht());

        Assert.That(transport.Gesendet, Is.Empty);
    }
}
