using System.Net.Http.Json;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Infrastruktur;

/// Legt ueber `POST /users` (mit einem Administrator-Token) einen Benutzer mit der
/// gewuenschten Rolle an und liefert dessen Access-Token - gebraucht von allen
/// Controller-Tests aus Plan 2/Stapel 1, die pruefen, dass ein Endpunkt fuer eine
/// bestimmte Rolle (nicht) offen ist (siehe UsersControllerTests.Patch_als_Nicht_Admin
/// fuer das gleiche, dort noch inline wiederholte Muster).
public static class Rollen
{
    private const string Passwort = "sicher-genug-123";

    public static async Task<string> Token(HttpClient client, string adminToken, string email, Role rolle)
    {
        using var anlegen = new HttpRequestMessage(HttpMethod.Post, "/users")
        {
            Content = JsonContent.Create(new { email, passwort = Passwort, role = rolle.ToString() }),
        };
        anlegen.Headers.Authorization = new("Bearer", adminToken);
        await client.SendAsync(anlegen);

        var login = await client.PostAsJsonAsync("/auth/login", new { email, password = Passwort });
        return (await login.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;
    }
}
