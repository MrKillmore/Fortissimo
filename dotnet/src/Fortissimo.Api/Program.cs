using Fortissimo.Api.Auth;
using Fortissimo.Api.Ausruestungsgegenstaende;
using Fortissimo.Api.Benachrichtigungen;
using Fortissimo.Api.Common;
using Fortissimo.Api.Dateianhaenge;
using Fortissimo.Api.Einzelproben;
using Fortissimo.Api.Erinnerungen;
using Fortissimo.Api.Erziehungsberechtigungen;
using Fortissimo.Api.Instrumentenzuordnungen;
using Fortissimo.Api.Instrumententypen;
using Fortissimo.Api.Kunden;
using Fortissimo.Api.Kundenpost;
using Fortissimo.Api.Mail;
using Fortissimo.Api.Mitglieder;
using Fortissimo.Api.Musikstuecke;
using Fortissimo.Api.Nachrichten;
using Fortissimo.Api.Pdf;
using Fortissimo.Api.Probenreihen;
using Fortissimo.Api.Protokoll;
using Fortissimo.Api.Push;
using Fortissimo.Api.Rechnungen;
using Fortissimo.Api.Spielauftraege;
using Fortissimo.Api.Stammdaten;
using Fortissimo.Api.Statistik;
using Fortissimo.Api.Storage;
using Fortissimo.Api.Terminarten;
using Fortissimo.Api.Termine;
using Fortissimo.Api.Users;
using Fortissimo.Api.Vereinsdaten;
using Fortissimo.Api.Version;
using Fortissimo.Api.Zeitplan;
using Fortissimo.Api.Zusagen;
using Fortissimo.Api.ZusageAntwort;
using Fortissimo.Data;
using Fortissimo.Shared;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Authorization;

var builder = WebApplication.CreateBuilder(args);
var konfig = new Konfiguration(builder.Configuration);
builder.Services.AddSingleton(konfig);
// Ein Aufschlag oben drauf, weil zum eigentlichen Dateiinhalt noch die uebrigen
// Multipart-Felder (kategorieId, entityType, entityId) und -Trenner kommen; die genaue
// Grenze fuer die Datei selbst zieht DateianhaengeService anhand von MaxUploadBytes exakt.
const long UploadAufschlagBytes = 1024 * 1024;
var maxAnfragegroesse = konfig.MaxUploadBytes + UploadAufschlagBytes;
builder.WebHost.ConfigureKestrel(k =>
{
    k.ListenAnyIP(konfig.Port);
    // Kestrels eigener Standard (rund 30 MB) liegt unter dem produktiv konfigurierten
    // MAX_UPLOAD_MB=100 und wuerde sonst greifen, bevor der Upload-Endpunkt selbst pruefen
    // kann.
    k.Limits.MaxRequestBodySize = maxAnfragegroesse;
});
// Gleiche Ueberlegung wie bei Kestrel oben, aber fuer ASP.NETs eigene Multipart-Grenze
// (Standard 128 MB) - ohne diese Zeile wuerde ein hoeher als 128 MB konfiguriertes
// MAX_UPLOAD_MB von dieser Grenze statt von der eigenen abgeschnitten.
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = maxAnfragegroesse);

builder.Services.AddFortissimoDbContext(DatenbankUrl.NachNpgsql(konfig.DatabaseUrl));
builder.Services.AddControllers(o =>
    {
        o.Filters.Add(new AuthorizeFilter());
        // Ein fehlender Rumpf ergibt eine deutsche 400 - warum das nicht das Framework
        // selbst uebernimmt, steht in Common/RumpfWache.cs.
        o.Filters.Add<RumpfWache>();
    })
    .AddJsonOptions(o => JsonEinstellungen.Anwenden(o.JsonSerializerOptions))
    .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = JsonEinstellungen.Validierungsantwort);
builder.Services.AddFortissimoAuth(konfig);
builder.Services.AddSingleton<VersionService>();
builder.Services.AddScoped<IProtokoll, ProtokollService>();
// Der Transport, und davor die Weiche, die entscheidet, wer tatsaechlich etwas bekommt
// (Mail/MailWeiche.cs). Reihenfolge ist wesentlich: Jeder Aufrufer bekommt die WEICHE
// eingespritzt, sie haelt den Transport. Wuerde `MailVersand` direkt als `IMailVersand`
// registriert, liefe der Schutz ins Leere.
builder.Services.AddScoped<MailVersand>();
builder.Services.AddScoped<IMailVersand>(sp => new MailWeiche(
    sp.GetRequiredService<MailVersand>(),
    sp.GetRequiredService<Konfiguration>(),
    sp.GetRequiredService<IProtokoll>(),
    sp.GetRequiredService<ILogger<MailWeiche>>()));
// Alle Repository- und Service-Klassen der Fachmodule auf einmal - sie haben dieselbe
// Form und standen bis hierher als 46 gleichlautende Zeilen da. Welche drei ausgenommen
// bleiben und warum, steht in Common/Moduldienste.cs.
builder.Services.AddFortissimoModule();
builder.Services.AddScoped<IAuthService, AuthService>();
// Von Hand, weil AddFortissimoModule nur Klassen auf "…Service"/"…Repository" einsammelt
// und diese hier schlicht `Einladung` heisst - am Aufrufort liest sich
// `einladung.Sende(...)` besser als `einladungsService.Sende(...)`. Faellt der Eintrag weg,
// laesst sich UsersService nicht mehr aufloesen und die Benutzertests werden rot.
builder.Services.AddScoped<Einladung>();
// PushKonfiguration liest die VAPID-Konfiguration (samt Warnung ohne Schluessel) genau
// einmal: AddHttpClient<IPush, PushDienst> legt PushDienst als typisierten Client an, und
// typisierte Clients sind immer transient - ohne den Singleton lieffe die Pruefung bei
// jeder Anfrage (z. B. jedem GET /push/schluessel) erneut (siehe PushKonfiguration).
builder.Services.AddSingleton<PushKonfiguration>();
builder.Services.AddHttpClient<IPush, PushDienst>();
if (!builder.Environment.IsEnvironment("Test"))
{
    // MinioStorage baut im Konstruktor bereits eine Verbindung auf und legt im
    // Hosted-Service den Bucket an - im Testhost gibt es kein MinIO dafuer
    // (Fakes.Einhaengen ersetzt IStorage dort durch SpeicherFake).
    builder.Services.AddSingleton<MinioStorage>();
    builder.Services.AddSingleton<IStorage>(sp => sp.GetRequiredService<MinioStorage>());
    builder.Services.AddHostedService(sp => sp.GetRequiredService<MinioStorage>());
}
builder.Services.AddZeitplanAufgabe<ProtokollBereinigung>();
// Taeglicher Erinnerungslauf (0 7 * * * Europe/Berlin).
builder.Services.AddZeitplanAufgabe<ErinnerungenLauf>();
// Taegliche Geburtstagsmail an die Verwaltung (0 7 * * * Europe/Berlin).
builder.Services.AddZeitplanAufgabe<GeburtstagsLauf>();
builder.Services.AddSingleton<ZeitplanSignal>();
builder.Services.AddSingleton<ZeitplanLaeufer>();
builder.Services.AddScoped<LaufOptionen>();
builder.Services.AddHostedService<ZeitplanDienst>();
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    // Caddy steht davor; nur Loopback und private Netze duerfen X-Forwarded-For setzen.
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear(); o.KnownProxies.Clear();
    foreach (var netz in new[] { "127.0.0.0/8", "10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "::1/128" })
        o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(netz));
});
// Benachrichtigungen sind die Zustellschicht (kein eigenes Repository, siehe
// BenachrichtigungService); Kundenpost haengt nur an Mail/Dateianhaenge, nicht an der
// Zustellschicht (siehe KundenpostService).
// Erinnerungen: taegliche Automatik, baut auf Benachrichtigungen auf.
// Nachrichten: Rundschreiben, Empfaengeraufloesung ueber die Zustellschicht, dazu die
// naechtliche Bereinigung (30 3 * * *).
builder.Services.AddZeitplanAufgabe<NachrichtenBereinigung>();
// Mein: kein eigenes Repository, haengt an BenachrichtigungService fuer die selbst
// verfasste Nachricht.
// PdfSchriften.Registrieren() muss vor dem ersten Rendern gelaufen sein - hier statisch,
// nicht ueber DI, weil QuestPDFs FontManager ein prozessweiter Zustand ist (kein Scope).
PdfSchriften.Registrieren();
// Beide erzeugen sofort ein PDF und legen es in der Kundenakte ab.
// Statistik: kein eigenes Repository, der Service fragt die Datenbank direkt ab.

var app = builder.Build();
app.UseForwardedHeaders();
app.UseMiddleware<FehlerMiddleware>();
app.UseFortissimoAuth();
app.MapControllers();
// Unbekannte Routen antworten mit {"message":"Cannot GET /pfad","error":"Not Found",
// "statusCode":404} statt eines leeren 404 - MapFallback greift nur, wenn keine andere
// Route passte. Die Ueberladung ohne Pattern mappt intern "{*path:nonfile}" und
// ueberspringt damit jeden Pfad, dessen letztes Segment einen Punkt enthaelt - "{*pfad}"
// faengt wirklich alles.
app.MapFallback("{*pfad}", ctx => FehlerMiddleware.Schreibe(ctx, 404, $"Cannot {ctx.Request.Method} {ctx.Request.Path}", "Not Found"));

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<FortissimoDbContext>();
    var stand = await DatenbankStart.Vorbereiten(db, CancellationToken.None);
    var adminNeu = await Seed.Ausfuehren(db, konfig.SeedAdminEmail, konfig.SeedAdminPassword, CancellationToken.None);
    app.Logger.LogInformation("Datenbank: {Stand}; Administrator {Email} {Status}", stand, konfig.SeedAdminEmail, adminNeu ? "angelegt" : "existiert bereits");
    var version = scope.ServiceProvider.GetRequiredService<VersionService>().Get().Version;
    await scope.ServiceProvider.GetRequiredService<IProtokoll>().Info(ProtokollBereich.SYSTEM, $"Anwendung gestartet, Version {version}");
}

app.Run();

public partial class Program { }
