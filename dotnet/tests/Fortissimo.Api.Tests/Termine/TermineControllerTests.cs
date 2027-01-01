using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Termine;

public class TermineControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;
    private int terminartId;
    private int instrumententypId;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("termine-controller");
        client = fabrik.CreateClient();
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        adminToken = (await r.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;

        using var vortragsartenReq = Anfrage(HttpMethod.Get, "/stammdaten/vortragsarten", adminToken);
        var vortragsarten = await (await client.SendAsync(vortragsartenReq)).Content.ReadFromJsonAsync<JsonElement>();
        var vortragsartId = vortragsarten.EnumerateArray().First().GetProperty("id").GetInt32();

        using var itReq = Anfrage(HttpMethod.Post, "/instrumententypen", adminToken, new { wert = "Piccolo-Te", vortragsartIds = new[] { vortragsartId } });
        var it = await (await client.SendAsync(itReq)).Content.ReadFromJsonAsync<JsonElement>();
        instrumententypId = it.GetProperty("id").GetInt32();

        using var taReq = Anfrage(HttpMethod.Post, "/terminarten", adminToken, new
        { wert = "Hochzeit-Te", preisvorschlagCent = 60000, mindestbesetzung = new[] { new { instrumententypId, stimme = 1, anzahl = 2 } } });
        var ta = await (await client.SendAsync(taReq)).Content.ReadFromJsonAsync<JsonElement>();
        terminartId = ta.GetProperty("id").GetInt32();
    }

    [OneTimeTearDown] public void Teardown() { client.Dispose(); fabrik.Dispose(); }

    private HttpRequestMessage Anfrage(HttpMethod methode, string pfad, string token, object? rumpf = null)
    {
        var req = new HttpRequestMessage(methode, pfad);
        if (rumpf is not null) req.Content = JsonContent.Create(rumpf);
        req.Headers.Authorization = new("Bearer", token);
        return req;
    }

    private async Task<JsonElement> NeuerTermin(string bezeichnung = "Hochzeit Müller", object? zusatz = null)
    {
        var rumpf = new Dictionary<string, object?>
        { ["bezeichnung"] = bezeichnung, ["datum"] = "2026-06-01", ["terminartId"] = terminartId };
        if (zusatz is not null)
            foreach (var p in zusatz.GetType().GetProperties()) rumpf[p.Name] = p.GetValue(zusatz);
        using var req = Anfrage(HttpMethod.Post, "/termine", adminToken, rumpf);
        var antwort = await client.SendAsync(req);
        Assert.That(antwort.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        return await antwort.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Test]
    public async Task Ohne_Token_liefert_401()
    {
        var r = await client.GetAsync("/termine");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Get_als_Mitglied_liefert_403()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-termine@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Get, "/termine", mitgliedToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Post_liefert_201_und_uebernimmt_Preis_und_Mindestbesetzung_der_Terminart()
    {
        var t = await NeuerTermin();
        Assert.That(t.GetProperty("preisCent").GetInt32(), Is.EqualTo(60000));
        var mindestbesetzung = t.GetProperty("mindestbesetzung").EnumerateArray().ToArray();
        Assert.That(mindestbesetzung, Has.Length.EqualTo(1));
        Assert.That(mindestbesetzung[0].GetProperty("terminId").GetInt32(), Is.EqualTo(t.GetProperty("id").GetInt32()));
    }

    [Test]
    public async Task Post_ohne_Terminart_liefert_400()
    {
        using var req = Anfrage(HttpMethod.Post, "/termine", adminToken, new { bezeichnung = "X", datum = "2026-06-01" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Post_mit_unbekannter_Terminart_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Post, "/termine", adminToken, new { bezeichnung = "X", datum = "2026-06-01", terminartId = 999999 });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    // Trap-Regression (nested-response-roundtrip-validation-bug): die GET-Zeile traegt
    // "id" und "terminId" - das PATCH-DTO (MindestbesetzungSchreibDto) kennt beide
    // Felder nicht.
    [Test]
    public async Task Patch_mit_der_GET_Form_der_Mindestbesetzung_wird_abgelehnt()
    {
        var angelegt = await NeuerTermin("Hochzeit-Trap");
        var id = angelegt.GetProperty("id").GetInt32();
        var mindestbesetzung = angelegt.GetProperty("mindestbesetzung");

        using var patch = Anfrage(HttpMethod.Patch, $"/termine/{id}", adminToken, new { mindestbesetzung });
        var r = await client.SendAsync(patch);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        var meldungen = j.GetProperty("message").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.That(meldungen, Has.Some.Contains("darf nicht angegeben werden"));
    }

    [Test]
    public async Task Patch_unbekannter_Termin_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Patch, "/termine/9999", adminToken, new { bezeichnung = "X" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    // Beweis ueber die echte HTTP-Leitung (Anfrage-Deserialisierung, ZeitstempelKonvention,
    // Antwort-Serialisierung), nicht nur auf Service-Ebene - siehe
    // MitgliederControllerTests.Geburtsdatum_uebersteht_den_JSON_Wire_Roundtrip fuer
    // dasselbe Muster bei einem reinen Datumsfeld.
    [Test]
    public async Task Datum_uebersteht_den_JSON_Wire_Roundtrip()
    {
        var angelegt = await NeuerTermin("Datums-Roundtrip");
        var id = angelegt.GetProperty("id").GetInt32();

        using var get = Anfrage(HttpMethod.Get, $"/termine/{id}", adminToken);
        var geladen = await (await client.SendAsync(get)).Content.ReadFromJsonAsync<JsonElement>();
        var datum = DateTime.Parse(geladen.GetProperty("datum").GetString()!);
        Assert.That(datum.Date, Is.EqualTo(new DateTime(2026, 6, 1)));
    }

    // Das zweite datumsfoermige Feld eines Termins - dieselbe Wire-Pipeline, aber
    // nullbar und Grundlage der Antwortfrist (siehe AntwortfristTests und
    // ZusageAntwortControllerTests).
    [Test]
    public async Task ZusageAblaufdatum_uebersteht_den_JSON_Wire_Roundtrip()
    {
        var angelegt = await NeuerTermin("Ablauf-Roundtrip", new { zusageAblaufdatum = "2026-05-15" });
        var id = angelegt.GetProperty("id").GetInt32();

        using var get = Anfrage(HttpMethod.Get, $"/termine/{id}", adminToken);
        var geladen = await (await client.SendAsync(get)).Content.ReadFromJsonAsync<JsonElement>();
        var ablauf = DateTime.Parse(geladen.GetProperty("zusageAblaufdatum").GetString()!);
        Assert.That(ablauf.Date, Is.EqualTo(new DateTime(2026, 5, 15)));
    }

    // Beweist nebenbei, dass die literale Route "jahre" nicht von der int-Route
    // "{id:int}" verschluckt wird.
    [Test]
    public async Task Get_jahre_liefert_das_aktuelle_Jahr()
    {
        using var req = Anfrage(HttpMethod.Get, "/termine/jahre", adminToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var jahre = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(jahre.EnumerateArray().Select(j => j.GetInt32()), Does.Contain(DateTime.UtcNow.Year));
    }

    [Test]
    public async Task Get_ohne_Jahr_liefert_die_Vorgaenge_Form()
    {
        await NeuerTermin("Vorgaenge-Form");
        using var req = Anfrage(HttpMethod.Get, "/termine", adminToken);
        var liste = await (await client.SendAsync(req)).Content.ReadFromJsonAsync<JsonElement>();
        var erster = liste.EnumerateArray().First();
        Assert.That(erster.TryGetProperty("spielauftrag", out _), Is.True);
        Assert.That(erster.TryGetProperty("zusageZahlen", out _), Is.False);
    }

    [Test]
    public async Task Get_mit_Jahr_liefert_die_Zusagen_Form()
    {
        var angelegt = await NeuerTermin("Zusagen-Form");
        using var req = Anfrage(HttpMethod.Get, "/termine?jahr=2026", adminToken);
        var liste = await (await client.SendAsync(req)).Content.ReadFromJsonAsync<JsonElement>();
        var eigener = liste.EnumerateArray().Single(t => t.GetProperty("id").GetInt32() == angelegt.GetProperty("id").GetInt32());
        Assert.That(eigener.TryGetProperty("zusageZahlen", out var zz), Is.True);
        Assert.That(zz.GetProperty("gesamt").GetInt32(), Is.EqualTo(0));
        Assert.That(eigener.TryGetProperty("spielauftrag", out _), Is.False);
    }

    [Test]
    public async Task Anwesenheit_setzen_und_lesen_ueber_HTTP()
    {
        using var mitgliedStatus = Anfrage(HttpMethod.Get, "/stammdaten/mitgliedsstatus", adminToken);
        var status = await (await client.SendAsync(mitgliedStatus)).Content.ReadFromJsonAsync<JsonElement>();
        var mitgliedsstatusId = status.EnumerateArray().First().GetProperty("id").GetInt32();
        using var mReq = Anfrage(HttpMethod.Post, "/mitglieder", adminToken, new { vorname = "Anwesenheit", nachname = "Termin", mitgliedsstatusId });
        var mitglied = await (await client.SendAsync(mReq)).Content.ReadFromJsonAsync<JsonElement>();
        var mitgliedId = mitglied.GetProperty("id").GetInt32();

        var termin = await NeuerTermin("Anwesenheit-Termin");
        var terminId = termin.GetProperty("id").GetInt32();

        using var setReq = Anfrage(HttpMethod.Put, $"/termine/{terminId}/anwesenheit", adminToken, new { mitgliedIds = new[] { mitgliedId } });
        Assert.That((await client.SendAsync(setReq)).StatusCode, Is.EqualTo(HttpStatusCode.OK));

        using var getReq = Anfrage(HttpMethod.Get, $"/termine/{terminId}/anwesenheit", adminToken);
        var liste = await (await client.SendAsync(getReq)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(liste.EnumerateArray().Select(e => e.GetInt32()), Is.EquivalentTo(new[] { mitgliedId }));
    }

    [Test]
    public async Task Anwesenheit_setzen_mit_doppelter_Mitglied_Id_liefert_400()
    {
        var termin = await NeuerTermin("Anwesenheit-Duplikat");
        var terminId = termin.GetProperty("id").GetInt32();
        using var req = Anfrage(HttpMethod.Put, $"/termine/{terminId}/anwesenheit", adminToken, new { mitgliedIds = new[] { 1, 1 } });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }
    // -- Termin ins naechste Jahr kopieren (Nutzer am 2026-10-03) ---------------------
    //
    // "Eine Kombination aus Neuer Termin + Vorbelegung der alten Werte + neues Termindatum
    // in einem Jahr." Die Kopie gilt als Vorschlag (Status ANGEFRAGT) und wird danach von
    // Hand bestaetigt - oder eben nicht.

    /// Die Termindaten kommen mit, und zwar ALLE verabredeten. Die Fixture setzt jedes
    /// Feld auf einen Wert, den ein Standardwert nicht haette - sonst bliebe gruen, was ein
    /// Feld schlicht vergisst.
    [Test]
    public async Task Die_Kopie_uebernimmt_die_Termindaten()
    {
        var quelle = await NeuerTermin("Stadtfest 2026", new
        {
            datum = "2026-06-14",            // ein Sonntag
            kundeId = (int?)null,
            preisCent = 123400,
            oeffentlichSichtbar = true,
            auftrittsort = "Marktplatz",
            auftrittsortUhrzeit = "19:00",
            treffpunkt = "Vereinsheim",
            treffpunktUhrzeit = "18:15",
            dauerGesamtMinuten = 180,
            dauerAuftrittMinuten = 90,
            ablaufplan = "Einmarsch, drei Stuecke, Ausmarsch",
        });

        var kopie = await Kopiere(quelle.GetProperty("id").GetInt32());

        Assert.Multiple(() =>
        {
            Assert.That(kopie.GetProperty("id").GetInt32(), Is.Not.EqualTo(quelle.GetProperty("id").GetInt32()),
                "die Kopie ist ein eigener Termin");
            Assert.That(kopie.GetProperty("bezeichnung").GetString(), Is.EqualTo("Stadtfest 2026"));
            Assert.That(kopie.GetProperty("terminartId").GetInt32(), Is.EqualTo(terminartId));
            Assert.That(kopie.GetProperty("preisCent").GetInt32(), Is.EqualTo(123400));
            Assert.That(kopie.GetProperty("oeffentlichSichtbar").GetBoolean(), Is.True);
            Assert.That(kopie.GetProperty("auftrittsort").GetString(), Is.EqualTo("Marktplatz"));
            Assert.That(kopie.GetProperty("auftrittsortUhrzeit").GetString(), Is.EqualTo("19:00"));
            Assert.That(kopie.GetProperty("treffpunkt").GetString(), Is.EqualTo("Vereinsheim"));
            Assert.That(kopie.GetProperty("treffpunktUhrzeit").GetString(), Is.EqualTo("18:15"));
            Assert.That(kopie.GetProperty("dauerGesamtMinuten").GetInt32(), Is.EqualTo(180));
            Assert.That(kopie.GetProperty("dauerAuftrittMinuten").GetInt32(), Is.EqualTo(90));
            Assert.That(kopie.GetProperty("ablaufplan").GetString(), Is.EqualTo("Einmarsch, drei Stuecke, Ausmarsch"));
        });
    }

    /// Das Datum wandert ein Jahr weiter auf denselben WOCHENTAG: Sonntag, 14.06.2026 wird
    /// Sonntag, 13.06.2027. Die Regel selbst hat eigene Tests (`FolgeterminTests`); hier
    /// geht es darum, dass der Endpunkt sie auch benutzt.
    [Test]
    public async Task Die_Kopie_liegt_ein_Jahr_spaeter_am_selben_Wochentag()
    {
        var quelle = await NeuerTermin("Umzug", new { datum = "2026-06-14" });

        var kopie = await Kopiere(quelle.GetProperty("id").GetInt32());

        Assert.That(kopie.GetProperty("datum").GetDateTime().Date, Is.EqualTo(new DateTime(2027, 6, 13)));
    }

    /// Der Vorschlag ist als solcher erkennbar: Status ANGEFRAGT, egal wie der Quelltermin
    /// stand. Deshalb wird die Quelle vorher ausdruecklich auf BESTAETIGT gesetzt.
    [Test]
    public async Task Die_Kopie_ist_angefragt_auch_wenn_die_Quelle_bestaetigt_war()
    {
        var quelle = await NeuerTermin("Bestaetigter Auftritt", new { datum = "2026-06-14" });
        var id = quelle.GetProperty("id").GetInt32();
        using var patch = Anfrage(HttpMethod.Patch, $"/termine/{id}", adminToken, new { status = "BESTAETIGT" });
        Assert.That((await client.SendAsync(patch)).StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var kopie = await Kopiere(id);

        Assert.That(kopie.GetProperty("status").GetString(), Is.EqualTo("ANGEFRAGT"));
    }

    /// **Die wichtigste Zusicherung dieser Gruppe** (ausdrueckliche Warnung des Nutzers:
    /// "Die Zusagen duerfen NICHT mitgenommen werden!"). Der Quelltermin bekommt eine
    /// echte Zusage; die Kopie muss ohne dastehen - sonst stuenden Zusagen zu einem Termin
    /// im Raum, den niemand bestaetigt hat, und die Erinnerungsautomatik schriebe Leute an.
    [Test]
    public async Task Die_Kopie_bekommt_KEINE_Zusagen_mit()
    {
        var quelle = await NeuerTermin("Mit Zusagen", new { datum = "2026-06-14" });
        var quellId = quelle.GetProperty("id").GetInt32();

        var mitgliedsstatusId = (await Hole("/stammdaten/mitgliedsstatus")).EnumerateArray().First().GetProperty("id").GetInt32();
        using var mReq = Anfrage(HttpMethod.Post, "/mitglieder", adminToken,
            new { vorname = "Kopier", nachname = "Test", mitgliedsstatusId });
        var mitglied = await (await client.SendAsync(mReq)).Content.ReadFromJsonAsync<JsonElement>();
        using var zReq = Anfrage(HttpMethod.Post, $"/termine/{quellId}/zusagen", adminToken,
            new { mitgliedId = mitglied.GetProperty("id").GetInt32() });
        Assert.That((await client.SendAsync(zReq)).StatusCode, Is.EqualTo(HttpStatusCode.Created));

        var kopie = await Kopiere(quellId);

        var zusagenDerKopie = await Hole($"/termine/{kopie.GetProperty("id").GetInt32()}/zusagen");
        var zusagenDerQuelle = await Hole($"/termine/{quellId}/zusagen");
        Assert.Multiple(() =>
        {
            Assert.That(zusagenDerKopie.GetArrayLength(), Is.Zero, "die Kopie hat keine Zusagen");
            Assert.That(zusagenDerQuelle.GetArrayLength(), Is.EqualTo(1), "und die Quelle behaelt ihre");
        });
    }

    /// Die Mindestbesetzung gehoert zu den Termindaten und kommt mit - sie steht am Termin,
    /// nicht an der Terminart, und waere sonst bei jeder Kopie neu einzutragen.
    [Test]
    public async Task Die_Kopie_uebernimmt_die_Mindestbesetzung()
    {
        var quelle = await NeuerTermin("Mit Besetzung", new
        {
            datum = "2026-06-14",
            mindestbesetzung = new[] { new { instrumententypId, stimme = 2, anzahl = 5 } },
        });

        var kopie = await Kopiere(quelle.GetProperty("id").GetInt32());

        var zeilen = kopie.GetProperty("mindestbesetzung").EnumerateArray().ToList();
        Assert.That(zeilen, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(zeilen[0].GetProperty("instrumententypId").GetInt32(), Is.EqualTo(instrumententypId));
            Assert.That(zeilen[0].GetProperty("stimme").GetInt32(), Is.EqualTo(2));
            Assert.That(zeilen[0].GetProperty("anzahl").GetInt32(), Is.EqualTo(5));
        });
    }

    /// **Ein Termin ohne Preis bleibt ohne Preis.** Die gewoehnliche Anlage faellt auf den
    /// Preisvorschlag der Terminart zurueck (hier 60000) - fuer eine KOPIE waere das
    /// falsch: Aus "nicht erfasst" wuerde stillschweigend eine Gage, und am Termin
    /// erschiene ein Abrechnungsreiter, den der Quelltermin nie hatte.
    [Test]
    public async Task Ein_Termin_ohne_Preis_bekommt_in_der_Kopie_keinen()
    {
        // Der Preis muss NACHTRAEGLICH geleert werden: Die Anlage faellt bei fehlendem
        // Preis auf den Preisvorschlag der Terminart zurueck (hier 60000), ein Termin ohne
        // Preis laesst sich ueber POST also gar nicht erzeugen. Genau dieser Rueckfall ist
        // der Grund, warum die Kopie das Repository direkt ruft - er darf bei ihr nicht
        // greifen.
        var angelegt = await NeuerTermin("Ohne Preis", new { datum = "2026-06-14" });
        var quellId = angelegt.GetProperty("id").GetInt32();
        using var leeren = Anfrage(HttpMethod.Patch, $"/termine/{quellId}", adminToken, new { preisCent = (int?)null });
        Assert.That((await client.SendAsync(leeren)).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var quelle = await Hole($"/termine/{quellId}");
        Assert.That(quelle.GetProperty("preisCent").ValueKind, Is.EqualTo(JsonValueKind.Null), "Ausgangslage");

        var kopie = await Kopiere(quelle.GetProperty("id").GetInt32());

        Assert.That(kopie.GetProperty("preisCent").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    /// Die Zusagefrist des Vorjahrs waere in der Kopie laengst abgelaufen und wuerde die
    /// Erinnerungsautomatik sofort ausloesen. Sie bleibt deshalb leer; ohne sie faellt die
    /// Frist auf das Termindatum zurueck (siehe Antwortfrist.Stichtag).
    [Test]
    public async Task Die_Kopie_uebernimmt_die_Zusagefrist_NICHT()
    {
        var quelle = await NeuerTermin("Mit Frist", new { datum = "2026-06-14", zusageAblaufdatum = "2026-05-01" });

        var kopie = await Kopiere(quelle.GetProperty("id").GetInt32());

        Assert.That(kopie.GetProperty("zusageAblaufdatum").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    [Test]
    public async Task Kopieren_eines_unbekannten_Termins_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Post, "/termine/999999/kopie", adminToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Kopieren_als_Mitglied_liefert_403()
    {
        var quelle = await NeuerTermin("Fuer die Rechtepruefung", new { datum = "2026-06-14" });
        var token = await Rollen.Token(client, adminToken, "mitglied-kopie@example.org", Role.MITGLIED);

        using var req = Anfrage(HttpMethod.Post, $"/termine/{quelle.GetProperty("id").GetInt32()}/kopie", token);
        var r = await client.SendAsync(req);

        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Delete_liefert_204_und_der_Termin_ist_danach_weg()
    {
        var id = (await NeuerTermin("Doppelt erfasst")).GetProperty("id").GetInt32();

        using var loeschen = Anfrage(HttpMethod.Delete, $"/termine/{id}", adminToken);
        var antwort = await client.SendAsync(loeschen);
        using var danach = Anfrage(HttpMethod.Get, $"/termine/{id}", adminToken);
        var nachher = await client.SendAsync(danach);

        Assert.That(antwort.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(nachher.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Delete_eines_abgeschlossenen_Termins_liefert_409_und_der_Termin_bleibt()
    {
        var id = (await NeuerTermin("Abgeschlossen")).GetProperty("id").GetInt32();
        using var patch = Anfrage(HttpMethod.Patch, $"/termine/{id}", adminToken, new { status = "ABGESCHLOSSEN" });
        Assert.That((await client.SendAsync(patch)).StatusCode, Is.EqualTo(HttpStatusCode.OK));

        using var loeschen = Anfrage(HttpMethod.Delete, $"/termine/{id}", adminToken);
        var antwort = await client.SendAsync(loeschen);

        Assert.That(antwort.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(await antwort.Content.ReadAsStringAsync(), Does.Contain("abgeschlossen"));
        Assert.That((await Hole($"/termine/{id}")).GetProperty("id").GetInt32(), Is.EqualTo(id));
    }

    [Test]
    public async Task Delete_ohne_Token_liefert_401_und_als_Mitglied_403()
    {
        var id = (await NeuerTermin("Geschuetzt")).GetProperty("id").GetInt32();
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-loeschen@example.org", Role.MITGLIED);

        var ohne = await client.DeleteAsync($"/termine/{id}");
        using var alsMitglied = Anfrage(HttpMethod.Delete, $"/termine/{id}", mitgliedToken);
        var mitglied = await client.SendAsync(alsMitglied);

        Assert.That(ohne.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(mitglied.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Delete_eines_unbekannten_Termins_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Delete, "/termine/999999", adminToken);

        Assert.That((await client.SendAsync(req)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Die_Loeschvorschau_nennt_Loeschbarkeit_und_Umfang()
    {
        var id = (await NeuerTermin("Vorschau")).GetProperty("id").GetInt32();

        var vorschau = await Hole($"/termine/{id}/loeschvorschau");

        Assert.That(vorschau.GetProperty("loeschbar").GetBoolean(), Is.True);
        Assert.That(vorschau.GetProperty("zusagen").GetInt32(), Is.EqualTo(0));
        Assert.That(vorschau.GetProperty("hatSpielauftrag").GetBoolean(), Is.False);
    }

    [Test]
    public async Task Vorabbenachrichtigung_ohne_Zusagen_liefert_409()
    {
        var id = (await NeuerTermin("Ohne Zusagen")).GetProperty("id").GetInt32();

        using var vorschau = Anfrage(HttpMethod.Post, $"/termine/{id}/vorabbenachrichtigung/vorschau", adminToken, new { });
        using var senden = Anfrage(HttpMethod.Post, $"/termine/{id}/vorabbenachrichtigung", adminToken, new { vortext = "Hallo" });

        Assert.That((await client.SendAsync(vorschau)).StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That((await client.SendAsync(senden)).StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }

    [Test]
    public async Task Vorabbenachrichtigung_mit_zu_langem_Vortext_liefert_400()
    {
        var id = (await NeuerTermin("Zu lang")).GetProperty("id").GetInt32();

        using var req = Anfrage(HttpMethod.Post, $"/termine/{id}/vorabbenachrichtigung", adminToken, new { vortext = new string('x', 2001) });

        Assert.That((await client.SendAsync(req)).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Vorabbenachrichtigung_ohne_Token_liefert_401_und_als_Mitglied_403()
    {
        var id = (await NeuerTermin("Rechte")).GetProperty("id").GetInt32();
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-vorab@example.org", Role.MITGLIED);

        var ohne = await client.PostAsJsonAsync($"/termine/{id}/vorabbenachrichtigung", new { });
        using var alsMitglied = Anfrage(HttpMethod.Post, $"/termine/{id}/vorabbenachrichtigung", mitgliedToken, new { });

        Assert.That(ohne.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That((await client.SendAsync(alsMitglied)).StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Vorabbenachrichtigung_fuer_einen_unbekannten_Termin_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Post, "/termine/999999/vorabbenachrichtigung", adminToken, new { });

        Assert.That((await client.SendAsync(req)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    private async Task<JsonElement> Kopiere(int id)
    {
        using var req = Anfrage(HttpMethod.Post, $"/termine/{id}/kopie", adminToken);
        var antwort = await client.SendAsync(req);
        Assert.That(antwort.StatusCode, Is.EqualTo(HttpStatusCode.Created), "POST /termine/{id}/kopie");
        return await antwort.Content.ReadFromJsonAsync<JsonElement>();
    }

    private async Task<JsonElement> Hole(string pfad)
    {
        using var req = Anfrage(HttpMethod.Get, pfad, adminToken);
        var antwort = await client.SendAsync(req);
        Assert.That(antwort.StatusCode, Is.EqualTo(HttpStatusCode.OK), pfad);
        return await antwort.Content.ReadFromJsonAsync<JsonElement>();
    }
}
