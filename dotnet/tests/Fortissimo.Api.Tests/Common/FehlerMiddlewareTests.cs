using Fortissimo.Api.Common;
using Fortissimo.Api.Protokoll;
using Fortissimo.Shared;
using Fortissimo.Shared.Protokoll;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Fortissimo.Api.Tests.Common;

public class FehlerMiddlewareTests
{
    private sealed class FakeProtokoll : IProtokoll
    {
        public int FehlerAufrufe;
        public bool WirftBeimFehler;

        public Task Info(ProtokollBereich bereich, string text, string? details = null, string? benutzer = null) => Task.CompletedTask;
        public Task Warnung(ProtokollBereich bereich, string text, string? details = null, string? benutzer = null) => Task.CompletedTask;

        public Task Fehler(ProtokollBereich bereich, string text, string? details = null, string? benutzer = null)
        {
            FehlerAufrufe++;
            return WirftBeimFehler ? throw new InvalidOperationException("Datenbank down") : Task.CompletedTask;
        }

        public Task<List<ProtokollEintragDto>> Liste(ProtokollFilterDto filter) => Task.FromResult(new List<ProtokollEintragDto>());
        public Task<BereinigungsErgebnis> Bereinige(DateTime jetzt, string? benutzer) => Task.FromResult(new BereinigungsErgebnis(0));
    }

    private static DefaultHttpContext Kontext(string methode = "GET")
    {
        var ctx = new DefaultHttpContext { Response = { Body = new MemoryStream() } };
        ctx.Request.Method = methode;
        ctx.Request.Path = "/x";
        return ctx;
    }

    private static async Task<(int Status, string Body, string? ContentType)> Antwort(DefaultHttpContext ctx)
    {
        ctx.Response.Body.Seek(0, SeekOrigin.Begin);
        using var reader = new StreamReader(ctx.Response.Body, leaveOpen: true);
        return (ctx.Response.StatusCode, await reader.ReadToEndAsync(), ctx.Response.ContentType);
    }

    // --- Schreibe: die statische Kernfunktion, die jeder Fehlerpfad am Ende aufruft ---

    [Test]
    public async Task Schreibe_erzeugt_den_Nest_Rumpf_mit_dem_richtigen_Content_Type()
    {
        var ctx = Kontext();
        await FehlerMiddleware.Schreibe(ctx, 404, "nicht gefunden", "Not Found");
        var (status, body, contentType) = await Antwort(ctx);

        Assert.That(status, Is.EqualTo(404));
        Assert.That(contentType, Is.EqualTo("application/json; charset=utf-8"));
        Assert.That(body, Is.EqualTo("{\"statusCode\":404,\"message\":\"nicht gefunden\",\"error\":\"Not Found\"}"));
    }

    [Test]
    public async Task Schreibe_gibt_ein_String_Array_als_JSON_Array_aus()
    {
        var ctx = Kontext();
        await FehlerMiddleware.Schreibe(ctx, 400, new[] { "a", "b" }, "Bad Request");
        var (_, body, _) = await Antwort(ctx);

        Assert.That(body, Is.EqualTo("{\"statusCode\":400,\"message\":[\"a\",\"b\"],\"error\":\"Bad Request\"}"));
    }

    // --- InvokeAsync: die drei Pfade, die ein Endpunkt verlassen kann ---

    [Test]
    public async Task HttpFehler_wird_unveraendert_als_Nest_Rumpf_geschrieben()
    {
        var ctx = Kontext();
        var mw = new FehlerMiddleware(_ => throw HttpFehler.Konflikt("existiert bereits"), NullLogger<FehlerMiddleware>.Instance);

        await mw.InvokeAsync(ctx, new FakeProtokoll());
        var (status, body, _) = await Antwort(ctx);

        Assert.That(status, Is.EqualTo(409));
        Assert.That(body, Is.EqualTo("{\"statusCode\":409,\"message\":\"existiert bereits\",\"error\":\"Conflict\"}"));
    }

    [Test]
    public async Task Datenbankfehler_wird_ueber_DatenbankFehler_uebersetzt()
    {
        var ctx = Kontext("POST");
        var pg = new PostgresException("Fehler", "ERROR", "ERROR", "23505", constraintName: "User_email_key");
        var mw = new FehlerMiddleware(_ => throw new DbUpdateException("db", pg), NullLogger<FehlerMiddleware>.Instance);

        await mw.InvokeAsync(ctx, new FakeProtokoll());
        var (status, body, _) = await Antwort(ctx);

        Assert.That(status, Is.EqualTo(409));
        Assert.That(body, Does.Contain("\"statusCode\":409"));
        Assert.That(body, Does.Contain("email"));
    }

    [Test]
    public async Task Unerwarteter_Fehler_wird_500_und_landet_im_Protokoll()
    {
        var ctx = Kontext();
        var protokoll = new FakeProtokoll();
        var mw = new FehlerMiddleware(_ => throw new InvalidOperationException("kaputt"), NullLogger<FehlerMiddleware>.Instance);

        await mw.InvokeAsync(ctx, protokoll);
        var (status, body, _) = await Antwort(ctx);

        Assert.That(status, Is.EqualTo(500));
        Assert.That(body, Is.EqualTo("{\"statusCode\":500,\"message\":\"Internal server error\",\"error\":\"Internal Server Error\"}"));
        Assert.That(protokoll.FehlerAufrufe, Is.EqualTo(1));
    }

    /// Regression fuer Finding 4: die Antwort muss stehen, auch wenn das Protokoll
    /// selbst (Task 6: DB-gestuetzt, in derselben schon fehlgeschlagenen Anfrage)
    /// beim Wegschreiben des Fehlers wirft.
    [Test]
    public async Task Fehlschlagende_Protokollierung_verhindert_die_Fehlerantwort_nicht()
    {
        var ctx = Kontext();
        var protokoll = new FakeProtokoll { WirftBeimFehler = true };
        var mw = new FehlerMiddleware(_ => throw new InvalidOperationException("kaputt"), NullLogger<FehlerMiddleware>.Instance);

        Assert.DoesNotThrowAsync(() => mw.InvokeAsync(ctx, protokoll));
        var (status, body, _) = await Antwort(ctx);

        Assert.That(status, Is.EqualTo(500));
        Assert.That(body, Is.EqualTo("{\"statusCode\":500,\"message\":\"Internal server error\",\"error\":\"Internal Server Error\"}"));
        Assert.That(protokoll.FehlerAufrufe, Is.EqualTo(1));
    }
}
