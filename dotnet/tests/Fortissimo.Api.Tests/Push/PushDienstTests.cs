using System.Net;
using Fortissimo.Api.Push;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Fortissimo.Api.Tests.Infrastruktur;

namespace Fortissimo.Api.Tests.Push;

public class PushDienstTests
{
    private FortissimoDbContext db = null!;
    private int userId;

    // Echtes P-256-Schluesselpaar statt fester Testkonstanten (siehe VapidTestSchluessel):
    // die WebPush-Bibliothek prueft den unkomprimierten oeffentlichen Punkt (65 Byte) und
    // lehnt frei erfundene Base64-Werte ab. VAPID-Schluessel und Abo-Schluessel brauchen
    // dieselbe Form.
    private static readonly (string Oeffentlich, string Privat) Vapid = VapidTestSchluessel.ErzeugeSchluesselpaar();
    private static readonly (string P256dh, string Auth) Abo = VapidTestSchluessel.ErzeugeAboSchluessel();

    [OneTimeSetUp]
    public async Task Setup()
    {
        db = new ServiceCollection().AddFortissimoDbContext(await Datenbanken.NeuLeer("push")).MitEntschaerfterEfWarnung().BuildServiceProvider().GetRequiredService<FortissimoDbContext>();
        await db.Database.MigrateAsync();
        var u = new User { Email = "p@test.local", PasswordHash = "x", Role = Role.MITGLIED };
        db.Users.Add(u); await db.SaveChangesAsync(); userId = u.Id;
    }

    [OneTimeTearDown]
    public void Teardown() => db.Dispose();

    private PushDienst Dienst(HttpStatusCode antwort, string? pub, string? priv)
    {
        var konfig = TestKonfiguration.Mit(("VAPID_PUBLIC_KEY", pub), ("VAPID_PRIVATE_KEY", priv));
        var pushKonfig = new PushKonfiguration(konfig, NullLogger<PushKonfiguration>.Instance);
        var http = new HttpClient(new AntwortHandler(antwort));
        return new PushDienst(db, new ProtokollFake(), pushKonfig, NullLogger<PushDienst>.Instance, http);
    }

    private PushDienst DienstMitVapid(HttpStatusCode antwort) => Dienst(antwort, Vapid.Oeffentlich, Vapid.Privat);

    [Test]
    public void Ohne_Schluessel_ist_Push_abgeschaltet()
    {
        var d = Dienst(HttpStatusCode.Created, null, null);
        Assert.That(d.IstAktiv, Is.False);
        Assert.That(d.OeffentlicherSchluessel, Is.Null);
    }

    [Test]
    public async Task Abo_wird_je_Endpoint_aufgefrischt_und_nur_vom_Besitzer_gekuendigt()
    {
        var d = DienstMitVapid(HttpStatusCode.Created);
        await d.Abonniere(userId, new PushAboDaten("https://push.example/1", "k1", "a1"));
        await d.Abonniere(userId, new PushAboDaten("https://push.example/1", "k2", "a2"));
        Assert.That(await db.PushAbos.CountAsync(a => a.UserId == userId), Is.EqualTo(1));
        Assert.That((await db.PushAbos.SingleAsync(a => a.UserId == userId)).P256dh, Is.EqualTo("k2"));

        await d.Kuendige(userId + 999, "https://push.example/1");
        Assert.That(await db.PushAbos.CountAsync(a => a.UserId == userId), Is.EqualTo(1), "fremde Kuendigung wirkt nicht");
        await d.Kuendige(userId, "https://push.example/1");
        Assert.That(await db.PushAbos.CountAsync(a => a.UserId == userId), Is.Zero);
    }

    [Test]
    public async Task Abgelaufenes_Abo_wird_bei_410_entfernt_und_erreicht_zaehlt_Erfolge()
    {
        await DienstMitVapid(HttpStatusCode.Created).Abonniere(userId, new PushAboDaten("https://push.example/2", Abo.P256dh, Abo.Auth));
        Assert.That(await DienstMitVapid(HttpStatusCode.Created).SendeAn(userId, new PushMeldung("Titel", "Text", "/mein")), Is.EqualTo(1));
        Assert.That(await DienstMitVapid(HttpStatusCode.Gone).SendeAn(userId, new PushMeldung("Titel", "Text")), Is.Zero);
        Assert.That(await db.PushAbos.AnyAsync(a => a.Endpoint == "https://push.example/2"), Is.False);
    }

    [Test]
    public async Task Werfendes_Protokoll_bricht_SendeAn_nicht_ab_und_zaehlt_verbleibende_Erfolge()
    {
        // Zwei Geraete: eines liefert 500 (allgemeiner Fehler -> Protokoll.Warnung, die
        // hier absichtlich wirft), das andere liefert 201 (Erfolg). Das kaputte Protokoll
        // darf den Versand an das zweite Geraet nicht verhindern.
        const string fehlerEndpoint = "https://push.example/3-fehler";
        const string erfolgEndpoint = "https://push.example/3-erfolg";
        var abo2 = VapidTestSchluessel.ErzeugeAboSchluessel();
        await DienstMitVapid(HttpStatusCode.Created).Abonniere(userId, new PushAboDaten(fehlerEndpoint, Abo.P256dh, Abo.Auth));
        await DienstMitVapid(HttpStatusCode.Created).Abonniere(userId, new PushAboDaten(erfolgEndpoint, abo2.P256dh, abo2.Auth));

        var konfig = TestKonfiguration.Mit(("VAPID_PUBLIC_KEY", Vapid.Oeffentlich), ("VAPID_PRIVATE_KEY", Vapid.Privat));
        var pushKonfig = new PushKonfiguration(konfig, NullLogger<PushKonfiguration>.Instance);
        var http = new HttpClient(new GemischteAntwortenHandler(fehlerEndpoint));
        var protokoll = new ProtokollFake { WirftBeiSchreiben = new InvalidOperationException("Protokoll kaputt") };
        var dienst = new PushDienst(db, protokoll, pushKonfig, NullLogger<PushDienst>.Instance, http);

        var erreicht = await dienst.SendeAn(userId, new PushMeldung("Titel", "Text"));
        Assert.That(erreicht, Is.EqualTo(1), "das werfende Protokoll darf den Versand an das naechste Geraet nicht verhindern");

        // Aufraeumen, damit andere Tests (die die Gesamtzahl der Abos des Nutzers zaehlen)
        // unabhaengig von der Ausfuehrungsreihenfolge bei null anfangen.
        await dienst.Kuendige(userId, fehlerEndpoint);
        await dienst.Kuendige(userId, erfolgEndpoint);
    }

    /// Antwortet je nach Ziel-Endpunkt unterschiedlich - fuer Tests, die einen
    /// Teilerfolg innerhalb eines einzigen `SendeAn`-Laufs brauchen.
    private sealed class GemischteAntwortenHandler(string fehlerEndpoint) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(r.RequestUri!.ToString() == fehlerEndpoint ? HttpStatusCode.InternalServerError : HttpStatusCode.Created));
    }
}
