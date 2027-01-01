using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Mein;

/// End-to-End-Tests fuer den Mitgliederbereich (mein.controller.ts). Ergaenzt
/// MeinServiceTests um den Wire-Vertrag (Statuscodes, Rollen) und beweist die
/// Autorisierung zusaetzlich mit echten Tokens zweier verschiedener Konten - nicht nur
/// durch direkte Service-Aufrufe mit einer beliebigen userId.
///
/// Kein Rollen-Filter am Controller (siehe MeinController): jede angemeldete Rolle darf
/// hierher, deshalb testen die Rollen-Tests hier nur "ohne Token" und "ohne verknuepftes
/// Mitglied", nicht "falsche Rolle".
public class MeinControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;
    private int terminartId;
    private int mitgliedsstatusId;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("mein-controller");
        client = fabrik.CreateClient();
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        adminToken = (await r.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;

        using var taReq = Anfrage(HttpMethod.Post, "/terminarten", adminToken, new { wert = "Hochzeit-Mein", mindestbesetzung = Array.Empty<object>() });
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

    private async Task<int> NeuesMitglied(string nachname)
    {
        using var req = Anfrage(HttpMethod.Post, "/mitglieder", adminToken, new { vorname = "Mein", nachname, mitgliedsstatusId });
        var m = await (await client.SendAsync(req)).Content.ReadFromJsonAsync<JsonElement>();
        return m.GetProperty("id").GetInt32();
    }

    /// Legt ein Mitglied samt verknuepftem Benutzerkonto an und liefert dessen
    /// Access-Token - die Grundlage jedes Autorisierungsbeweises hier.
    private async Task<(int MitgliedId, string Token)> NeuesVerknuepftesMitglied(string nachname, string email)
    {
        var mitgliedId = await NeuesMitglied(nachname);
        using var anlegen = Anfrage(HttpMethod.Post, "/users", adminToken, new { email, passwort = "sicher-genug-123", role = "MITGLIED", mitgliedId });
        await client.SendAsync(anlegen);
        var login = await client.PostAsJsonAsync("/auth/login", new { email, password = "sicher-genug-123" });
        var token = (await login.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;
        return (mitgliedId, token);
    }

    private async Task<int> NeuerTermin(string bezeichnung, string datum = "2099-06-01", string? zusageAblaufdatum = null)
    {
        using var req = Anfrage(HttpMethod.Post, "/termine", adminToken, new { bezeichnung, datum, terminartId, zusageAblaufdatum });
        var t = await (await client.SendAsync(req)).Content.ReadFromJsonAsync<JsonElement>();
        return t.GetProperty("id").GetInt32();
    }

    private async Task<(int Id, string Uuid)> NeueZusage(int terminId, int mitgliedId)
    {
        using var req = Anfrage(HttpMethod.Post, $"/termine/{terminId}/zusagen", adminToken, new { mitgliedId });
        var z = await (await client.SendAsync(req)).Content.ReadFromJsonAsync<JsonElement>();
        return (z.GetProperty("id").GetInt32(), z.GetProperty("uuid").GetString()!);
    }

    // -- Anmeldung allgemein -----------------------------------------------------------

    [Test]
    public async Task Ohne_Token_liefert_401()
    {
        var r = await client.GetAsync("/mein/profil");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Ohne_verknuepftes_Mitglied_liefert_404()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/users", adminToken, new { email = "ohne-mitglied@example.org", passwort = "sicher-genug-123", role = "MITGLIED" });
        await client.SendAsync(anlegen);
        var login = await client.PostAsJsonAsync("/auth/login", new { email = "ohne-mitglied@example.org", password = "sicher-genug-123" });
        var token = (await login.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;

        using var req = Anfrage(HttpMethod.Get, "/mein/profil", token);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    // -- Profil ---------------------------------------------------------------------------

    [Test]
    public async Task GetProfil_liefert_das_eigene_Profil()
    {
        var (_, token) = await NeuesVerknuepftesMitglied("ProfilEigenes", "profil-eigenes@example.org");

        using var req = Anfrage(HttpMethod.Get, "/mein/profil", token);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var profil = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(profil.GetProperty("nachname").GetString(), Is.EqualTo("ProfilEigenes"));
    }

    [Test]
    public async Task Patch_Profil_aendert_nur_das_gesendete_Feld()
    {
        var (_, token) = await NeuesVerknuepftesMitglied("ProfilPatch", "profil-patch@example.org");

        using var req = Anfrage(HttpMethod.Patch, "/mein/profil", token, new { strasse = "Neuer Weg 1" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var profil = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(profil.GetProperty("strasse").GetString(), Is.EqualTo("Neuer Weg 1"));
        Assert.That(profil.GetProperty("plz").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    [Test]
    public async Task Patch_Profil_mit_ungueltiger_Email_liefert_400()
    {
        var (_, token) = await NeuesVerknuepftesMitglied("ProfilEmail", "profil-email@example.org");

        using var req = Anfrage(HttpMethod.Patch, "/mein/profil", token, new { email = "keine-email" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    // Deckt die Projektregel ab: BenachrichtigungPerEmail ist NOT NULL, ein explizites
    // null muss abgelehnt werden statt die Spalte zu leeren (FeldPflicht).
    [Test]
    public async Task Patch_Profil_mit_explizitem_null_bei_BenachrichtigungPerEmail_liefert_400()
    {
        var (_, token) = await NeuesVerknuepftesMitglied("ProfilBenachrichtigung", "profil-benachrichtigung@example.org");

        using var req = Anfrage(HttpMethod.Patch, "/mein/profil", token, new { benachrichtigungPerEmail = (bool?)null });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Patch_Profil_ohne_Rumpf_liefert_400()
    {
        using var req = new HttpRequestMessage(HttpMethod.Patch, "/mein/profil") { Content = new StringContent("null", System.Text.Encoding.UTF8, "application/json") };
        var (_, token) = await NeuesVerknuepftesMitglied("ProfilOhneRumpf", "profil-ohne-rumpf@example.org");
        req.Headers.Authorization = new("Bearer", token);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    // -- Termine und Zusagen: Kernbeweis der Autorisierung -----------------------------

    [Test]
    public async Task GetTermine_liefert_nur_eigene_Zusagen_nicht_die_eines_fremden_Mitglieds()
    {
        var (mitgliedA, tokenA) = await NeuesVerknuepftesMitglied("TermineA", "termine-a@example.org");
        var (mitgliedB, _) = await NeuesVerknuepftesMitglied("TermineB", "termine-b@example.org");
        var terminId = await NeuerTermin("Termin-Trennung");
        await NeueZusage(terminId, mitgliedA);
        await NeueZusage(terminId, mitgliedB);

        using var req = Anfrage(HttpMethod.Get, "/mein/termine", tokenA);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var termine = await r.Content.ReadFromJsonAsync<JsonElement>();
        var eigene = termine.EnumerateArray().Where(t => t.GetProperty("termin").GetProperty("bezeichnung").GetString() == "Termin-Trennung").ToList();
        Assert.That(eigene, Has.Count.EqualTo(1), "Mitglied A darf nur die eigene Zusage sehen, nicht die von Mitglied B");
        Assert.That(eigene[0].GetProperty("fuerMitgliedId").GetInt32(), Is.EqualTo(mitgliedA));
    }

    // Kernbeweis: Mitglied A kann die Zusage von Mitglied B nicht per PATCH aendern.
    [Test]
    public async Task Patch_Zusage_eines_fremden_Mitglieds_liefert_403()
    {
        var (_, tokenA) = await NeuesVerknuepftesMitglied("ZusageA", "zusage-a@example.org");
        var (mitgliedB, _) = await NeuesVerknuepftesMitglied("ZusageB", "zusage-b@example.org");
        var terminId = await NeuerTermin("Zusage-Trennung");
        var (zusageId, _) = await NeueZusage(terminId, mitgliedB);

        using var req = Anfrage(HttpMethod.Patch, $"/mein/zusagen/{zusageId}", tokenA, new { status = "ZUGESAGT" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));

        using var kontrolle = Anfrage(HttpMethod.Get, $"/mitglieder/{mitgliedB}/zusagen", adminToken);
        var liste = await (await client.SendAsync(kontrolle)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(liste.EnumerateArray().Single().GetProperty("status").GetString(), Is.EqualTo("OFFEN"), "die fremde Zusage darf nicht veraendert worden sein");
    }

    [Test]
    public async Task Patch_Zusage_der_eigenen_Zusage_liefert_200_und_setzt_den_Status()
    {
        var (mitgliedId, token) = await NeuesVerknuepftesMitglied("ZusageEigene", "zusage-eigene@example.org");
        var terminId = await NeuerTermin("Zusage-Eigene");
        var (zusageId, _) = await NeueZusage(terminId, mitgliedId);

        using var req = Anfrage(HttpMethod.Patch, $"/mein/zusagen/{zusageId}", token, new { status = "ZUGESAGT" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var zusage = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(zusage.GetProperty("status").GetString(), Is.EqualTo("ZUGESAGT"));
    }

    [Test]
    public async Task Patch_Zusage_mit_Status_OFFEN_liefert_400()
    {
        var (mitgliedId, token) = await NeuesVerknuepftesMitglied("ZusageOffen", "zusage-offen@example.org");
        var terminId = await NeuerTermin("Zusage-Offen");
        var (zusageId, _) = await NeueZusage(terminId, mitgliedId);

        using var req = Anfrage(HttpMethod.Patch, $"/mein/zusagen/{zusageId}", token, new { status = "OFFEN" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Patch_Zusage_nach_Ablauf_der_Frist_liefert_403()
    {
        var (mitgliedId, token) = await NeuesVerknuepftesMitglied("ZusageFrist", "zusage-frist@example.org");
        var terminId = await NeuerTermin("Zusage-Frist", zusageAblaufdatum: "2000-01-01");
        var (zusageId, _) = await NeueZusage(terminId, mitgliedId);

        using var req = Anfrage(HttpMethod.Patch, $"/mein/zusagen/{zusageId}", token, new { status = "ZUGESAGT" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Patch_Zusage_unbekannte_Id_liefert_404()
    {
        var (_, token) = await NeuesVerknuepftesMitglied("ZusageUnbekannt", "zusage-unbekannt@example.org");

        using var req = Anfrage(HttpMethod.Patch, "/mein/zusagen/999999", token, new { status = "ZUGESAGT" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    // -- Kalender-Download: dieselbe Sichtbarkeitsregel wie der Terminfeed -------------

    [Test]
    public async Task GetTerminKalender_fuer_fremde_Zusage_liefert_404()
    {
        var (_, tokenA) = await NeuesVerknuepftesMitglied("KalenderA", "kalender-a@example.org");
        var (mitgliedB, _) = await NeuesVerknuepftesMitglied("KalenderB", "kalender-b@example.org");
        var terminId = await NeuerTermin("Kalender-Trennung");
        var (zusageId, _) = await NeueZusage(terminId, mitgliedB);

        using var req = Anfrage(HttpMethod.Get, $"/mein/termine/{zusageId}/kalender", tokenA);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task GetTerminKalender_fuer_eigene_Zusage_liefert_ICS()
    {
        var (mitgliedId, token) = await NeuesVerknuepftesMitglied("KalenderEigene", "kalender-eigene@example.org");
        var terminId = await NeuerTermin("Kalender-Eigene");
        var (zusageId, _) = await NeueZusage(terminId, mitgliedId);

        using var req = Anfrage(HttpMethod.Get, $"/mein/termine/{zusageId}/kalender", token);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(r.Content.Headers.ContentType!.MediaType, Is.EqualTo("text/calendar"));
        var text = await r.Content.ReadAsStringAsync();
        Assert.That(text, Does.Contain("BEGIN:VCALENDAR"));
        Assert.That(text, Does.Contain("SUMMARY:Kalender-Eigene"));
    }

    // -- Terminliste als PDF -----------------------------------------------------------------

    /// <summary>Ein Mitglied bekommt seine Terminliste als PDF – auch ohne Rolle der Verwaltung.</summary>
    [Test]
    public async Task GetTerminliste_liefert_dem_Mitglied_ein_PDF()
    {
        var (mitgliedId, token) = await NeuesVerknuepftesMitglied("ListeEigene", "liste-eigene@example.org");
        var terminId = await NeuerTermin("Liste-Eigene");
        await NeueZusage(terminId, mitgliedId);

        using var req = Anfrage(HttpMethod.Get, "/mein/termine/liste", token);
        var r = await client.SendAsync(req);

        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(r.Content.Headers.ContentType!.MediaType, Is.EqualTo("application/pdf"));
        var bytes = await r.Content.ReadAsByteArrayAsync();
        Assert.That(System.Text.Encoding.ASCII.GetString(bytes, 0, 4), Is.EqualTo("%PDF"));
    }

    /// <summary>Ohne Anmeldung gibt es keine Terminliste.</summary>
    [Test]
    public async Task GetTerminliste_ohne_Token_liefert_401()
    {
        using var req = Anfrage(HttpMethod.Get, "/mein/termine/liste");
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    // -- Proben ---------------------------------------------------------------------------

    // Bewusste Abweichung vom TS-Original (dort 200 mit Rumpf "null"): ASP.NET Cores
    // Standardformatierer (HttpNoContentOutputFormatter) macht aus einem null-Rueckgabewert
    // grundsaetzlich 204 No Content, unabhaengig vom deklarierten Rueckgabetyp - das
    // umzubiegen wuerde eine globale MVC-Option fuer diesen einen Endpunkt aendern. Fuers
    // Frontend ist das ohne Belang: `response.ok` gilt fuer 204 genauso wie fuer 200, und
    // ein leerer Rumpf wird dort identisch zu einem "null"-Rumpf als `null` interpretiert
    // (siehe fetchMeineProben in api-client.ts: `text ? JSON.parse(text) : null`).
    /// Bis zum 2026-09-15 war das eine 204 mit leerem Rumpf - der Endpunkt gab eine einzelne
    /// Probenreihe oder null zurueck, und ASP.NET Core macht aus null grundsaetzlich 204.
    /// Jetzt ist es eine Liste, und "keine Reihe" ist eine leere Liste: eine gewoehnliche
    /// 200. Das Frontend kam mit beidem zurecht, der Vertrag ist trotzdem ein anderer.
    [Test]
    public async Task GetProben_ohne_Probenreihe_liefert_eine_leere_Liste()
    {
        var (_, token) = await NeuesVerknuepftesMitglied("ProbenOhne", "proben-ohne@example.org");

        using var req = Anfrage(HttpMethod.Get, "/mein/proben", token);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var text = await r.Content.ReadAsStringAsync();
        Assert.That(text, Is.EqualTo("[]"));
    }

    // -- Verzeichnis ------------------------------------------------------------------------

    [Test]
    public async Task GetVerzeichnis_liefert_200_fuer_jede_angemeldete_Rolle()
    {
        var (_, token) = await NeuesVerknuepftesMitglied("VerzeichnisAufruf", "verzeichnis-aufruf@example.org");

        using var req = Anfrage(HttpMethod.Get, "/mein/verzeichnis", token);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var liste = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(liste.EnumerateArray().Any(m => m.GetProperty("nachname").GetString() == "VerzeichnisAufruf"), Is.True);
    }

    // -- Nachrichten: Postfach-Autorisierung --------------------------------------------

    [Test]
    public async Task Post_Nachricht_liefert_201()
    {
        var (_, token) = await NeuesVerknuepftesMitglied("NachrichtAbsender", "nachricht-absender@example.org");
        var empfaenger = await NeuesMitglied("NachrichtEmpfaenger");

        using var req = Anfrage(HttpMethod.Post, "/mein/nachrichten", token, new
        {
            betreff = "Mitfahrgelegenheit", text = "Ich hole dich ab.", kanaele = new[] { "EMAIL" }, empfaengerMitgliedIds = new[] { empfaenger },
        });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Created));
    }

    [Test]
    public async Task Post_Nachricht_mit_unbekanntem_Empfaenger_liefert_400()
    {
        var (_, token) = await NeuesVerknuepftesMitglied("NachrichtUnbekannt", "nachricht-unbekannt@example.org");

        using var req = Anfrage(HttpMethod.Post, "/mein/nachrichten", token, new
        {
            betreff = "B", text = "T", kanaele = new[] { "PUSH" }, empfaengerMitgliedIds = new[] { 999999 },
        });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Post_Nachricht_ohne_Betreff_liefert_400()
    {
        var (_, token) = await NeuesVerknuepftesMitglied("NachrichtOhneBetreff", "nachricht-ohne-betreff@example.org");
        var empfaenger = await NeuesMitglied("NachrichtOhneBetreffEmpfaenger");

        using var req = Anfrage(HttpMethod.Post, "/mein/nachrichten", token, new
        {
            betreff = "", text = "T", kanaele = new[] { "PUSH" }, empfaengerMitgliedIds = new[] { empfaenger },
        });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Post_Nachricht_mit_doppelten_Empfaenger_Ids_liefert_400()
    {
        var (_, token) = await NeuesVerknuepftesMitglied("NachrichtDoppelt", "nachricht-doppelt@example.org");
        var empfaenger = await NeuesMitglied("NachrichtDoppeltEmpfaenger");

        using var req = Anfrage(HttpMethod.Post, "/mein/nachrichten", token, new
        {
            betreff = "B", text = "T", kanaele = new[] { "PUSH" }, empfaengerMitgliedIds = new[] { empfaenger, empfaenger },
        });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    // Kernbeweis: das Postfach eines Mitglieds zeigt keine an ein anderes Mitglied
    // gerichtete Nachricht.
    [Test]
    public async Task GetNachrichten_zeigt_nur_die_eigenen_nicht_die_eines_fremden_Mitglieds()
    {
        var (mitgliedEmpfaenger, tokenEmpfaenger) = await NeuesVerknuepftesMitglied("PostfachEmpfaenger", "postfach-empfaenger@example.org");
        var (_, tokenFremd) = await NeuesVerknuepftesMitglied("PostfachFremd", "postfach-fremd@example.org");

        using var senden = Anfrage(HttpMethod.Post, "/mein/nachrichten", tokenEmpfaenger, new
        {
            betreff = "Nur fuer mich", text = "T", kanaele = new[] { "EMAIL" }, empfaengerMitgliedIds = new[] { mitgliedEmpfaenger },
        });
        await client.SendAsync(senden);

        using var eigenes = Anfrage(HttpMethod.Get, "/mein/nachrichten", tokenEmpfaenger);
        var eigeneListe = await (await client.SendAsync(eigenes)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(eigeneListe.EnumerateArray().Any(n => n.GetProperty("betreff").GetString() == "Nur fuer mich"), Is.True);

        using var fremdes = Anfrage(HttpMethod.Get, "/mein/nachrichten", tokenFremd);
        var fremdeListe = await (await client.SendAsync(fremdes)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(fremdeListe.EnumerateArray().Any(n => n.GetProperty("betreff").GetString() == "Nur fuer mich"), Is.False);
    }
}
