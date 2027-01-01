using Fortissimo.Api.Benachrichtigungen;
using Fortissimo.Api.Zeitplan;
using Fortissimo.Api.Erinnerungen;
using Fortissimo.Api.Protokoll;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Shared;
using Fortissimo.Shared.Protokoll;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fortissimo.Api.Tests.Erinnerungen;

// Deckt den taeglichen Anstoss selbst ab (siehe ErinnerungenService.taeglicherLauf im
// TS-Original): ein Fehler darf weder den Aufrufer mitreissen (ZeitplanDienst faengt
// zwar ohnehin jeden Aufgabenfehler ab, siehe ZeitplanDienstTests, aber ErinnerungenLauf
// muss ihn zusaetzlich selbst protokollieren) noch, bei Erfolg, das Protokoll auslassen.
public class ErinnerungenLaufTests
{
    private sealed class ProtokollSpion : IProtokoll
    {
        public List<(ProtokollBereich Bereich, string Text, string? Details)> InfoEintraege { get; } = [];
        public List<(ProtokollBereich Bereich, string Text, string? Details)> FehlerEintraege { get; } = [];

        public Task Info(ProtokollBereich b, string text, string? details = null, string? benutzer = null)
        {
            InfoEintraege.Add((b, text, details));
            return Task.CompletedTask;
        }

        public Task Warnung(ProtokollBereich b, string text, string? details = null, string? benutzer = null) => Task.CompletedTask;

        public Task Fehler(ProtokollBereich b, string text, string? details = null, string? benutzer = null)
        {
            FehlerEintraege.Add((b, text, details));
            return Task.CompletedTask;
        }

        public Task<List<ProtokollEintragDto>> Liste(ProtokollFilterDto filter) => Task.FromResult(new List<ProtokollEintragDto>());
        public Task<BereinigungsErgebnis> Bereinige(DateTime jetzt, string? benutzer) => Task.FromResult(new BereinigungsErgebnis(0));
    }

    private FortissimoDbContext db = null!;
    private ErinnerungenService service = null!;
    private ProtokollSpion protokoll = null!;
    private ErinnerungenLauf lauf = null!;

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("erinnerungen-lauf");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();

        var benachrichtigung = new BenachrichtigungService(db, new MailFake(), new PushFake(), TestKonfiguration.Mit(), NullLogger<BenachrichtigungService>.Instance);
        service = new ErinnerungenService(db, benachrichtigung, TestKonfiguration.Mit(), new LaufOptionen(db));
        protokoll = new ProtokollSpion();
        lauf = new ErinnerungenLauf(service, protokoll, NullLogger<ErinnerungenLauf>.Instance);
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    [Test]
    public async Task Ein_erfolgreicher_Lauf_schreibt_eine_Zusammenfassung_ins_Protokoll()
    {
        var ergebnis = await lauf.Ausfuehren(CancellationToken.None);

        Assert.That(ergebnis.Erfolg, Is.True);
        Assert.That(ergebnis.Meldung, Does.StartWith("Erinnerungen:"));
        Assert.That(protokoll.InfoEintraege, Has.Count.EqualTo(1));
        Assert.That(protokoll.InfoEintraege[0].Bereich, Is.EqualTo(ProtokollBereich.ERINNERUNGEN));
        Assert.That(protokoll.InfoEintraege[0].Text, Does.Contain("Erinnerungen:"));
        Assert.That(protokoll.FehlerEintraege, Is.Empty);
    }

    [Test]
    public async Task Ein_fehlgeschlagener_Lauf_wird_protokolliert_und_reisst_den_Aufrufer_nicht_mit()
    {
        // Erzwingt einen echten Fehler (statt eines Mocks): der DbContext ist bereits
        // entsorgt, die erste Abfrage in ZusageErinnerungen schlaegt fehl.
        db.Dispose();

        LaufErgebnis? ergebnis = null;
        Assert.DoesNotThrowAsync(async () => ergebnis = await lauf.Ausfuehren(CancellationToken.None));

        Assert.That(ergebnis!.Erfolg, Is.False);

        Assert.That(protokoll.FehlerEintraege, Has.Count.EqualTo(1));
        Assert.That(protokoll.FehlerEintraege[0].Bereich, Is.EqualTo(ProtokollBereich.ERINNERUNGEN));
        Assert.That(protokoll.FehlerEintraege[0].Text, Is.EqualTo("Der tägliche Erinnerungslauf ist abgebrochen"));
        Assert.That(protokoll.FehlerEintraege[0].Details, Is.Not.Null.And.Not.Empty);
        Assert.That(protokoll.InfoEintraege, Is.Empty);
    }
}
