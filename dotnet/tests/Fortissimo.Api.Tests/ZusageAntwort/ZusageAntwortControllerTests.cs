using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.ZusageAntwort;

/// zusage-antwort ist der einzige Endpunkt in Stapel 4 ohne Anmeldung - die UUID im
/// Pfad ist das Geheimnis (siehe ZusageAntwortController). Diese Tests rufen ihn
/// deshalb konsequent OHNE Authorization-Header auf.
public class ZusageAntwortControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;
    private int terminartId;
    private int mitgliedsstatusId;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("zusage-antwort-controller");
        client = fabrik.CreateClient();
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        adminToken = (await r.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;

        using var taReq = Anfrage(HttpMethod.Post, "/terminarten", adminToken, new { wert = "Hochzeit-Za", mindestbesetzung = Array.Empty<object>() });
        var ta = await (await client.SendAsync(taReq)).Content.ReadFromJsonAsync<JsonElement>();
        terminartId = ta.GetProperty("id").GetInt32();

        using var statusReq = Anfrage(HttpMethod.Get, "/stammdaten/mitgliedsstatus", adminToken);
        var status = await (await client.SendAsync(statusReq)).Content.ReadFromJsonAsync<JsonElement>();
        mitgliedsstatusId = status.EnumerateArray().First().GetProperty("id").GetInt32();
    }

    [OneTimeTearDown] public void Teardown() { client.Dispose(); fabrik.Dispose(); }

    private HttpRequestMessage Anfrage(HttpMethod methode, string pfad, string? token = null, object? rumpf = null)
    {
        var req = new HttpRequestMessage(methode, pfad);
        if (rumpf is not null) req.Content = JsonContent.Create(rumpf);
        if (token is not null) req.Headers.Authorization = new("Bearer", token);
        return req;
    }

    /// Legt Termin, Mitglied und Zusage ueber die admin-geschuetzten Endpunkte an und
    /// liefert die UUID des Zusagesatzes - genau das Geheimnis, das der Link aus der
    /// Erinnerungsmail traegt.
    private async Task<string> NeueZusage(string zusageAblaufdatum, string vorname = "Max")
    {
        using var tReq = Anfrage(HttpMethod.Post, "/termine", adminToken, new
        {
            bezeichnung = "Frühlingsfest", datum = "2026-12-01", terminartId, zusageAblaufdatum,
            treffpunkt = "Vereinsheim", treffpunktUhrzeit = "09:30", auftrittsort = "Marktplatz", auftrittsortUhrzeit = "11:00",
        });
        var termin = await (await client.SendAsync(tReq)).Content.ReadFromJsonAsync<JsonElement>();
        var terminId = termin.GetProperty("id").GetInt32();

        using var mReq = Anfrage(HttpMethod.Post, "/mitglieder", adminToken, new { vorname, nachname = "Mustermann", mitgliedsstatusId });
        var mitglied = await (await client.SendAsync(mReq)).Content.ReadFromJsonAsync<JsonElement>();
        var mitgliedId = mitglied.GetProperty("id").GetInt32();

        using var zReq = Anfrage(HttpMethod.Post, $"/termine/{terminId}/zusagen", adminToken, new { mitgliedId });
        var zusage = await (await client.SendAsync(zReq)).Content.ReadFromJsonAsync<JsonElement>();

        using var listeReq = Anfrage(HttpMethod.Get, $"/termine/{terminId}/zusagen", adminToken);
        var liste = await (await client.SendAsync(listeReq)).Content.ReadFromJsonAsync<JsonElement>();
        return liste.EnumerateArray().Single(z => z.GetProperty("id").GetInt32() == zusage.GetProperty("id").GetInt32()).GetProperty("uuid").GetString()!;
    }

    private static string Datum(int tageVersetzt) => DateTime.UtcNow.Date.AddDays(tageVersetzt).ToString("yyyy-MM-dd");

    [Test]
    public async Task Get_ist_ohne_Anmeldung_erreichbar()
    {
        var uuid = await NeueZusage(Datum(30));
        var r = await client.GetAsync($"/zusage-antwort/{uuid}");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task Unbekannte_Uuid_liefert_404()
    {
        var r = await client.GetAsync("/zusage-antwort/gibtsnicht");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Liefert_Termin_und_Name_und_dass_noch_geantwortet_werden_kann()
    {
        var uuid = await NeueZusage(Datum(30), "Max");
        var j = await (await client.GetAsync($"/zusage-antwort/{uuid}")).Content.ReadFromJsonAsync<JsonElement>();

        Assert.That(j.GetProperty("mitgliedName").GetString(), Is.EqualTo("Max Mustermann"));
        Assert.That(j.GetProperty("bezeichnung").GetString(), Is.EqualTo("Frühlingsfest"));
        Assert.That(j.GetProperty("treffpunkt").GetString(), Is.EqualTo("Vereinsheim"));
        Assert.That(j.GetProperty("treffpunktUhrzeit").GetString(), Is.EqualTo("09:30"));
        Assert.That(j.GetProperty("auftrittsort").GetString(), Is.EqualTo("Marktplatz"));
        Assert.That(j.GetProperty("auftrittsortUhrzeit").GetString(), Is.EqualTo("11:00"));
        Assert.That(j.GetProperty("status").GetString(), Is.EqualTo("OFFEN"));
        Assert.That(j.GetProperty("antwortMoeglich").GetBoolean(), Is.True);
    }

    // Gibt nichts preis, was ueber diesen einen Termin hinausgeht: weder E-Mail-Adresse
    // noch Mitglieds-Id noch Termin-Id noch andere Termine - die Antwortform ist exakt
    // die zehn dokumentierten Felder von ZusageAnsichtDto, nicht mehr.
    [Test]
    public async Task Antwortform_traegt_nichts_ueber_den_Termin_hinaus()
    {
        var uuid = await NeueZusage(Datum(30));
        var j = await (await client.GetAsync($"/zusage-antwort/{uuid}")).Content.ReadFromJsonAsync<JsonElement>();

        var erwartet = new[]
        {
            "mitgliedName", "bezeichnung", "datum", "treffpunkt", "treffpunktUhrzeit",
            "auftrittsort", "auftrittsortUhrzeit", "status", "antwortBis", "antwortMoeglich",
        };
        var tatsaechlich = j.EnumerateObject().Select(p => p.Name).ToArray();
        Assert.That(tatsaechlich, Is.EquivalentTo(erwartet));
    }

    // Der Stichtag fuer die Anzeige ist das rohe Datum, nicht das normalisierte
    // Tagesende (siehe Antwortfrist.Stichtag) - ueber die echte HTTP-Leitung geprueft.
    [Test]
    public async Task AntwortBis_ist_das_rohe_Zusage_Ablaufdatum_nicht_das_Tagesende()
    {
        var ablaufdatum = Datum(30);
        var uuid = await NeueZusage(ablaufdatum);
        var j = await (await client.GetAsync($"/zusage-antwort/{uuid}")).Content.ReadFromJsonAsync<JsonElement>();
        // AdjustToUniversal/AssumeUniversal statt des Default-Verhaltens von DateTime.Parse:
        // eine "Z"-terminierte Zeichenkette wuerde sonst in die lokale Zeitzone des
        // Testlaufs konvertiert (hier CEST, +2h) - der Vergleich braucht beide Seiten in UTC.
        var stil = System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal;
        var antwortBis = DateTime.Parse(j.GetProperty("antwortBis").GetString()!, null, stil);
        Assert.That(antwortBis, Is.EqualTo(DateTime.Parse(ablaufdatum, null, stil)));
        Assert.That(antwortBis.TimeOfDay, Is.EqualTo(TimeSpan.Zero));
    }

    // Deadline-Vergleich ueber die echte HTTP-Leitung (Anfrage-Deserialisierung des
    // Datums, DB-Roundtrip, Antwortfrist.Ende gegen die tatsaechliche aktuelle Zeit) -
    // nicht nur ueber den direkten Service-Aufruf.
    [Test]
    public async Task Nach_Ablauf_der_Frist_meldet_die_Ansicht_antwortMoeglich_false()
    {
        var uuid = await NeueZusage(Datum(-2));
        var j = await (await client.GetAsync($"/zusage-antwort/{uuid}")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("antwortMoeglich").GetBoolean(), Is.False);
    }

    [Test]
    public async Task Antworten_ist_ohne_Anmeldung_moeglich_und_liefert_204()
    {
        var uuid = await NeueZusage(Datum(30));
        var r = await client.PostAsJsonAsync($"/zusage-antwort/{uuid}", new { status = "ZUGESAGT" });
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        var geladen = await (await client.GetAsync($"/zusage-antwort/{uuid}")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(geladen.GetProperty("status").GetString(), Is.EqualTo("ZUGESAGT"));
    }

    // Eine bereits gegebene Antwort darf geaendert werden, solange die Frist laeuft.
    [Test]
    public async Task Eine_bereits_gegebene_Antwort_laesst_sich_aendern()
    {
        var uuid = await NeueZusage(Datum(30));
        await client.PostAsJsonAsync($"/zusage-antwort/{uuid}", new { status = "ZUGESAGT" });
        var zweite = await client.PostAsJsonAsync($"/zusage-antwort/{uuid}", new { status = "ABGESAGT" });
        Assert.That(zweite.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        var geladen = await (await client.GetAsync($"/zusage-antwort/{uuid}")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(geladen.GetProperty("status").GetString(), Is.EqualTo("ABGESAGT"));
    }

    // Bewusst ohne OFFEN: Eine gegebene Antwort laesst sich aendern, nicht zuruecknehmen.
    [Test]
    public async Task Antworten_mit_OFFEN_liefert_400()
    {
        var uuid = await NeueZusage(Datum(30));
        var r = await client.PostAsJsonAsync($"/zusage-antwort/{uuid}", new { status = "OFFEN" });
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Antworten_mit_unbekanntem_Status_liefert_400()
    {
        var uuid = await NeueZusage(Datum(30));
        var r = await client.PostAsJsonAsync($"/zusage-antwort/{uuid}", new { status = "SOWAS_GIBTS_NICHT" });
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Antworten_fuer_unbekannte_Uuid_liefert_404()
    {
        var r = await client.PostAsJsonAsync("/zusage-antwort/gibtsnicht", new { status = "ZUGESAGT" });
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Antworten_nach_Ablauf_der_Frist_liefert_403_und_aendert_nichts()
    {
        var uuid = await NeueZusage(Datum(-2));
        var r = await client.PostAsJsonAsync($"/zusage-antwort/{uuid}", new { status = "ZUGESAGT" });
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("message").GetString(), Is.EqualTo("Die Frist für eine Rückmeldung ist abgelaufen"));

        var geladen = await (await client.GetAsync($"/zusage-antwort/{uuid}")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(geladen.GetProperty("status").GetString(), Is.EqualTo("OFFEN"));
    }
}
