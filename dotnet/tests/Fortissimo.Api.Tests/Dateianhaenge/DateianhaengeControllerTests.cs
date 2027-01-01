using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Dateianhaenge;

public class DateianhaengeControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;
    private int kategorieId;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("dateianhaenge-controller");
        client = fabrik.CreateClient();
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        adminToken = (await r.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;

        using var kategorienReq = Anfrage(HttpMethod.Get, "/stammdaten/dateikategorien", adminToken);
        var kategorien = await (await client.SendAsync(kategorienReq)).Content.ReadFromJsonAsync<JsonElement>();
        kategorieId = kategorien.EnumerateArray().First(w => w.GetProperty("wert").GetString() == "Dokument").GetProperty("id").GetInt32();
    }

    [OneTimeTearDown] public void Teardown() { client.Dispose(); fabrik.Dispose(); }

    private static HttpRequestMessage Anfrage(HttpMethod methode, string pfad, string token, HttpContent? rumpf = null)
    {
        var req = new HttpRequestMessage(methode, pfad);
        if (rumpf is not null) req.Content = rumpf;
        req.Headers.Authorization = new("Bearer", token);
        return req;
    }

    private HttpContent UploadInhalt(byte[] bytes, string dateiname, int? kategorie = null, string? entityType = null, int? entityId = null, string mimeType = "application/pdf")
    {
        var dateiInhalt = new ByteArrayContent(bytes);
        dateiInhalt.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(mimeType);
        var form = new MultipartFormDataContent
        {
            { dateiInhalt, "datei", dateiname },
            { new StringContent((kategorie ?? kategorieId).ToString()), "kategorieId" },
        };
        if (entityType is not null) form.Add(new StringContent(entityType), "entityType");
        if (entityId is not null) form.Add(new StringContent(entityId.Value.ToString()), "entityId");
        return form;
    }

    [Test]
    public async Task Ohne_Token_liefert_401()
    {
        var r = await client.GetAsync("/dateianhaenge");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Get_als_Mitglied_liefert_403()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-dateianhaenge@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Get, "/dateianhaenge", mitgliedToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Upload_ohne_Datei_liefert_400()
    {
        using var form = new MultipartFormDataContent { { new StringContent(kategorieId.ToString()), "kategorieId" } };
        using var req = Anfrage(HttpMethod.Post, "/dateianhaenge", adminToken, form);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Upload_ohne_kategorieId_liefert_400()
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent([1, 2, 3]), "datei", "x.bin" } };
        using var req = Anfrage(HttpMethod.Post, "/dateianhaenge", adminToken, form);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Upload_mit_unbekanntem_entityType_liefert_400()
    {
        using var form = UploadInhalt([1, 2, 3], "x.bin", entityType: "Instrument", entityId: 1);
        using var req = Anfrage(HttpMethod.Post, "/dateianhaenge", adminToken, form);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    // Kernanforderung des Berichts: ein echter Multipart-Upload gefolgt von einem echten
    // Download ueber die HTTP-Leitung, mit identischen Bytes und einem Umlaut-Dateinamen, der
    // den Umweg unbeschadet uebersteht (siehe DateianhaengeService: bewusst keine
    // Umlaut-Reparatur mehr, ASP.NET liefert den Namen schon korrekt).
    [Test]
    public async Task Upload_und_Download_liefern_identische_Bytes_und_erhalten_Umlaute_im_Dateinamen()
    {
        var bytes = Encoding.UTF8.GetBytes("Ein Testinhalt mit ein paar Bytes, %00 eingeschlossen.");
        using var uploadForm = UploadInhalt(bytes, "Tenorflöte.pdf");
        using var uploadReq = Anfrage(HttpMethod.Post, "/dateianhaenge", adminToken, uploadForm);
        var uploadResp = await client.SendAsync(uploadReq);
        Assert.That(uploadResp.StatusCode, Is.EqualTo(HttpStatusCode.Created));

        var angelegt = await uploadResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(angelegt.GetProperty("dateiname").GetString(), Is.EqualTo("Tenorflöte.pdf"));
        var id = angelegt.GetProperty("id").GetInt32();

        using var downloadReq = Anfrage(HttpMethod.Get, $"/dateianhaenge/{id}/download", adminToken);
        var downloadResp = await client.SendAsync(downloadReq);
        Assert.That(downloadResp.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var heruntergeladen = await downloadResp.Content.ReadAsByteArrayAsync();
        Assert.That(heruntergeladen, Is.EqualTo(bytes));
        Assert.That(downloadResp.Content.Headers.ContentType!.MediaType, Is.EqualTo("application/pdf"));

        var contentDisposition = downloadResp.Content.Headers.GetValues("Content-Disposition").Single();
        var dateinameImHeader = contentDisposition[(contentDisposition.IndexOf('"') + 1)..contentDisposition.LastIndexOf('"')];
        Assert.That(Uri.UnescapeDataString(dateinameImHeader), Is.EqualTo("Tenorflöte.pdf"));
    }

    [Test]
    public async Task Get_id_unbekannt_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Get, "/dateianhaenge/9999", adminToken);
        Assert.That((await client.SendAsync(req)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Delete_entfernt_den_Anhang_und_liefert_danach_404()
    {
        using var uploadForm = UploadInhalt([9, 9, 9], "z.bin");
        using var uploadReq = Anfrage(HttpMethod.Post, "/dateianhaenge", adminToken, uploadForm);
        var angelegt = await (await client.SendAsync(uploadReq)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var deleteReq = Anfrage(HttpMethod.Delete, $"/dateianhaenge/{id}", adminToken);
        var deleteResp = await client.SendAsync(deleteReq);
        Assert.That(deleteResp.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        using var getReq = Anfrage(HttpMethod.Get, $"/dateianhaenge/{id}", adminToken);
        Assert.That((await client.SendAsync(getReq)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
}

/// Eigene Fixture mit klein konfiguriertem MAX_UPLOAD_MB: prueft beide Stufen der
/// Obergrenze aus den Folgearbeiten (Program.cs) getrennt vom Rest der Controller-Tests, die
/// den produktionsnahen Default brauchen.
public class DateianhaengeUploadLimitTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;
    private int kategorieId;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("dateianhaenge-limit", maxUploadMb: 1);
        client = fabrik.CreateClient();
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        adminToken = (await r.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;

        using var kategorienReq = new HttpRequestMessage(HttpMethod.Get, "/stammdaten/dateikategorien");
        kategorienReq.Headers.Authorization = new("Bearer", adminToken);
        var kategorien = await (await client.SendAsync(kategorienReq)).Content.ReadFromJsonAsync<JsonElement>();
        kategorieId = kategorien.EnumerateArray().First(w => w.GetProperty("wert").GetString() == "Dokument").GetProperty("id").GetInt32();
    }

    [OneTimeTearDown] public void Teardown() { client.Dispose(); fabrik.Dispose(); }

    private HttpRequestMessage UploadRequest(int groesseBytes)
    {
        var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(new byte[groesseBytes]), "datei", "gross.bin" },
            { new StringContent(kategorieId.ToString()), "kategorieId" },
        };
        var req = new HttpRequestMessage(HttpMethod.Post, "/dateianhaenge") { Content = form };
        req.Headers.Authorization = new("Bearer", adminToken);
        return req;
    }

    // Business-Grenze aus DateianhaengeService (MAX_UPLOAD_MB=1 hier): innerhalb dessen, was
    // Kestrel/FormOptions noch durchlassen (siehe Program.cs: Aufschlag von 1 MiB), aber ueber
    // der konfigurierten Grenze - liefert den sauberen, deutschen 413 aus HttpFehler.ZuGross.
    [Test]
    public async Task Datei_ueber_der_konfigurierten_Grenze_liefert_413_im_Nest_Format()
    {
        using var req = UploadRequest((int)(1.5 * 1024 * 1024));
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge));

        var rumpf = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(rumpf.GetProperty("statusCode").GetInt32(), Is.EqualTo(413));
        Assert.That(rumpf.GetProperty("error").GetString(), Is.EqualTo("Payload Too Large"));
        Assert.That(rumpf.GetProperty("message").GetString(), Does.Contain("groß"));
    }

    // Weit ueber der konfigurierten Grenze - sogar ueber dem Aufschlag, den Kestrel/FormOptions
    // noch zulassen (siehe Program.cs). Hier greift nicht mehr der eigene Laengen-Check in
    // DateianhaengeService, sondern ASP.NETs eigene Multipart-Grenze
    // (FormOptions.MultipartBodyLengthLimit) - JsonEinstellungen.Validierungsantwort uebersetzt
    // das trotzdem in denselben sauberen 413 statt eines nackten Framework-Fehlers oder eines
    // rohen englischen 400 (siehe Kommentar dort).
    [Test]
    public async Task Datei_weit_ueber_der_Grenze_liefert_413_ueber_die_Rahmenwerk_Uebersetzung()
    {
        using var req = UploadRequest(4 * 1024 * 1024);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge));

        var rumpf = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(rumpf.GetProperty("statusCode").GetInt32(), Is.EqualTo(413));
        Assert.That(rumpf.GetProperty("error").GetString(), Is.EqualTo("Payload Too Large"));
    }

    // Review-Fund: JsonEinstellungen.AnfrageZuGrossMuster darf nicht auf den blossen
    // "Failed to read the request form."-Praefix anschlagen, den ASP.NET auch fuer
    // Lesefehler ausgibt, die keine Groessenueberschreitung sind (kaputte Boundary, Teil ohne
    // Content-Disposition, abgebrochene Uebertragung) - eine winzige, aber fehlerhafte
    // Multipart-Anfrage darf nicht als "zu groß" gemeldet werden.
    [Test]
    public async Task Fehlerhafter_aber_nicht_zu_grosser_Multipart_Rumpf_liefert_nicht_413()
    {
        const string boundary = "kaputte-boundary";
        // Ein Abschnitt ganz ohne Content-Disposition - ASP.NET lehnt das als
        // "Form section has invalid Content-Disposition value: " ab, weit unter jeder Groesse.
        var body = $"--{boundary}\r\nContent-Type: text/plain\r\n\r\nkein Content-Disposition\r\n--{boundary}--\r\n";
        var inhalt = new ByteArrayContent(Encoding.ASCII.GetBytes(body));
        inhalt.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("multipart/form-data") { Parameters = { new("boundary", boundary) } };

        using var req = new HttpRequestMessage(HttpMethod.Post, "/dateianhaenge") { Content = inhalt };
        req.Headers.Authorization = new("Bearer", adminToken);
        var r = await client.SendAsync(req);

        Assert.That(r.StatusCode, Is.Not.EqualTo(HttpStatusCode.RequestEntityTooLarge));
    }
}
