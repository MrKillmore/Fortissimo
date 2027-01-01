using System.Globalization;
using Fortissimo.Web;
using Fortissimo.Web.Api;
using Fortissimo.Web.Auth;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddMudServices();
builder.Services.AddSingleton<IBrowserSpeicher, BrowserSpeicher>();

// Alles unter /api - der Container reicht es an backend:3001 weiter und schneidet das
// Praefix ab (siehe nginx.conf). Deshalb braucht das Backend kein CORS.
var api = new Uri(new Uri(builder.HostEnvironment.BaseAddress), "api/");

// SINGLETON, nicht Scoped: `IHttpClientFactory` baut ihre Nachrichtenhandler in einem
// EIGENEN Scope auf. Als Scoped bekam der `AuthHandler` dadurch eine ANDERE
// TokenSpeicher-Instanz als die Komponenten - sein `Leere()` nach einem gescheiterten
// Erneuern loeste das `Geaendert`-Ereignis auf einer Instanz aus, die niemand abhoert.
// Sichtbar wurde das erst mit der Abmeldewache (v3.1.9): Der Benutzer blieb nach dem
// Entwerten seines Tokens auf der Seite stehen, obwohl der Speicher geleert war. In einer
// WebAssembly-Anwendung laeuft genau ein Benutzer je Browser - ein Singleton ist hier
// dasselbe wie "einer je Sitzung", nur ohne diese Falle.
builder.Services.AddSingleton<TokenSpeicher>();
builder.Services.AddScoped<ITokenErneuerung, TokenErneuerung>();
builder.Services.AddScoped<AuthHandler>();
builder.Services.AddScoped<FortissimoAuthStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(sp => sp.GetRequiredService<FortissimoAuthStateProvider>());
builder.Services.AddAuthorizationCore();

// Ohne AuthHandler: Die Erneuerung darf sich bei einem 401 nicht selbst aufrufen.
builder.Services.AddHttpClient(TokenErneuerung.RohClient, c => c.BaseAddress = api);
builder.Services.AddHttpClient<Api>(c => c.BaseAddress = api).AddHttpMessageHandler<AuthHandler>();

builder.Services.AddScoped<ISpaltenspeicher, Spaltenspeicher>();
builder.Services.AddScoped<IReihenfolgespeicher, Reihenfolgespeicher>();
builder.Services.AddScoped<IListenstandspeicher, Listenstandspeicher>();
builder.Services.AddScoped<Rueckmeldung>();
builder.Services.AddScoped<Dateien>();
builder.Services.AddScoped<Push>();
builder.Services.AddScoped<Ladeanzeige>();
// Versionsnummer und Vereinsname einmal je Sitzung holen statt in jeder Komponente:
// Kopfleiste und Sidebarfuss stehen nebeneinander und fragten sonst dasselbe zweimal.
builder.Services.AddScoped<Vereinsangaben>();

// Sortierung, Datums- und Zahlenformate der Oberflaeche sind deutsch, unabhaengig von der
// Spracheinstellung des Browsers - der Verein ist deutschsprachig, und eine halb
// englische Oberflaeche waere schlechter als eine ganz deutsche.
CultureInfo.DefaultThreadCurrentCulture = new CultureInfo("de-DE");
CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("de-DE");

await builder.Build().RunAsync();
