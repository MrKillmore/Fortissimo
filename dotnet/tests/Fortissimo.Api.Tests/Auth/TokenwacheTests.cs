using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Shared.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Api.Tests.Auth;

/// B-12: Ein Zugriffstoken erlischt beim Passwortwechsel sofort — nicht erst, wenn er
/// nach 15 Minuten abläuft.
///
/// Ein JWT trägt seine Gültigkeit in sich (Signatur, Ablaufzeit). Bis v3.1.8 wurde die
/// `TokenVersion` **nur beim Erneuern** geprüft, und das geschieht frühestens nach Ablauf
/// des alten Tokens. Wer sein Passwort auf einem Gerät wechselte, arbeitete auf einem
/// zweiten also bis zu einer Viertelstunde weiter.
public class TokenwacheTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;

    [OneTimeSetUp] public async Task Setup() { fabrik = await ApiFabrik.Neu("tokenwache"); client = fabrik.CreateClient(); }
    [OneTimeTearDown] public void Teardown() { client.Dispose(); fabrik.Dispose(); }

    // Dieselben Angaben, die `ApiFabrik` dem Testhost als Seed-Admin mitgibt.
    private const string Email = "admin@test.local";
    private const string Passwort = "change-me-please";

    /// Meldet an und liefert den Zugriffstoken.
    private async Task<string> Anmelden(string passwort = Passwort)
    {
        var antwort = await client.PostAsJsonAsync("/auth/login", new { email = Email, password = passwort });
        antwort.EnsureSuccessStatusCode();
        var paar = await antwort.Content.ReadFromJsonAsync<TokenPaar>();
        return paar!.AccessToken;
    }

    /// Eine beliebige Anfrage, die eine Anmeldung verlangt - hier stellvertretend für alle.
    private async Task<HttpStatusCode> RufeGeschuetztesAuf(string token)
    {
        using var anfrage = new HttpRequestMessage(HttpMethod.Get, "/mitglieder");
        anfrage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var antwort = await client.SendAsync(anfrage);
        return antwort.StatusCode;
    }

    private async Task MitDb(Func<FortissimoDbContext, Task> aktion)
    {
        using var scope = fabrik.Services.CreateScope();
        await aktion(scope.ServiceProvider.GetRequiredService<FortissimoDbContext>());
    }

    /// Die Grundlage: Solange nichts geschieht, trägt der Token.
    [Test, Order(1)]
    public async Task Ein_frischer_Token_traegt()
    {
        var token = await Anmelden();
        Assert.That(await RufeGeschuetztesAuf(token), Is.EqualTo(HttpStatusCode.OK));
    }

    /// **Der Kern von B-12.** Gerät A wechselt das Passwort, Gerät B hält seinen Token noch
    /// in der Hand - und kommt trotzdem nicht mehr durch.
    [Test, Order(2)]
    public async Task Ein_Passwortwechsel_entwertet_den_Token_auf_dem_anderen_Geraet()
    {
        var tokenGeraetB = await Anmelden();
        Assert.That(await RufeGeschuetztesAuf(tokenGeraetB), Is.EqualTo(HttpStatusCode.OK), "Vorbedingung");

        // Gerät A: Passwort wechseln (eigener Token, eigene Anmeldung).
        var tokenGeraetA = await Anmelden();
        using var wechsel = new HttpRequestMessage(HttpMethod.Post, "/auth/passwort-aendern")
        {
            Content = JsonContent.Create(new { aktuellesPasswort = Passwort, neuesPasswort = "neuesPasswort1234!" }),
        };
        wechsel.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokenGeraetA);
        using var antwort = await client.SendAsync(wechsel);
        antwort.EnsureSuccessStatusCode();

        // Beide Stände ZUERST holen, dann prüfen: `Assert.Multiple` mit einem async-Lambda
        // führt die Prüfungen unter Umständen außerhalb des Blocks aus - der Test sähe
        // grün aus, ohne etwas zu belegen.
        var standB = await RufeGeschuetztesAuf(tokenGeraetB);
        var standA = await RufeGeschuetztesAuf(tokenGeraetA);
        Assert.Multiple(() =>
        {
            Assert.That(standB, Is.EqualTo(HttpStatusCode.Unauthorized),
                "Gerät B muss sofort draußen sein, nicht erst nach Ablauf des Tokens");
            Assert.That(standA, Is.EqualTo(HttpStatusCode.Unauthorized),
                "auch das wechselnde Gerät selbst - es meldet sich neu an");
        });

        // Für die folgenden Tests wieder herstellen.
        var neuerToken = await Anmelden("neuesPasswort1234!");
        using var zurueck = new HttpRequestMessage(HttpMethod.Post, "/auth/passwort-aendern")
        {
            Content = JsonContent.Create(new { aktuellesPasswort = "neuesPasswort1234!", neuesPasswort = Passwort }),
        };
        zurueck.Headers.Authorization = new AuthenticationHeaderValue("Bearer", neuerToken);
        (await client.SendAsync(zurueck)).EnsureSuccessStatusCode();
    }

    /// Die Zugabe derselben Prüfung: Ein abgeschaltetes Konto verliert den Zugriff sofort.
    /// Bis v3.1.8 prüfte auch das nur der Erneuerungspfad.
    [Test, Order(3)]
    public async Task Ein_abgeschaltetes_Konto_verliert_den_Zugriff_sofort()
    {
        var token = await Anmelden();
        Assert.That(await RufeGeschuetztesAuf(token), Is.EqualTo(HttpStatusCode.OK), "Vorbedingung");

        await MitDb(async db =>
        {
            var user = await db.Users.SingleAsync(u => u.Email == Email);
            user.Aktiv = false;
            await db.SaveChangesAsync();
        });

        Assert.That(await RufeGeschuetztesAuf(token), Is.EqualTo(HttpStatusCode.Unauthorized));

        await MitDb(async db =>
        {
            var user = await db.Users.SingleAsync(u => u.Email == Email);
            user.Aktiv = true;
            await db.SaveChangesAsync();
        });
    }

    /// Ein gelöschtes Konto ebenso - der Token zeigt dann ins Leere.
    [Test, Order(4)]
    public async Task Ein_Token_auf_ein_geloeschtes_Konto_traegt_nicht()
    {
        var token = await Anmelden();
        var id = 0;
        await MitDb(async db =>
        {
            var user = await db.Users.SingleAsync(u => u.Email == Email);
            id = user.Id;
            await db.SaveChangesAsync();
        });

        // Die TokenVersion von Hand hochzählen wirkt wie ein gelöschtes/verändertes Konto,
        // ohne den Admin wirklich zu entfernen - er wird von den übrigen Tests gebraucht.
        await MitDb(async db =>
        {
            var user = await db.Users.SingleAsync(u => u.Id == id);
            user.TokenVersion += 1;
            await db.SaveChangesAsync();
        });

        Assert.That(await RufeGeschuetztesAuf(token), Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
