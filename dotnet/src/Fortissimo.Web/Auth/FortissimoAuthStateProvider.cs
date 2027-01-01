using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace Fortissimo.Web.Auth;

/// Uebersetzt das Zugangstoken in den Anmeldezustand, an dem `AuthorizeView` und
/// `[Authorize]` haengen. Beim ersten Aufruf wird versucht, aus dem Erneuerungstoken im
/// Browserspeicher eine Sitzung wiederherzustellen - das ist das Gegenstueck zum
/// `isInitializing` der bestehenden Oberflaeche.
public sealed class FortissimoAuthStateProvider : AuthenticationStateProvider, IDisposable
{
    private static readonly AuthenticationState Anonym = new(new ClaimsPrincipal(new ClaimsIdentity()));

    private readonly TokenSpeicher speicher;
    private readonly ITokenErneuerung erneuerung;
    private bool wiederhergestellt;

    public FortissimoAuthStateProvider(TokenSpeicher speicher, ITokenErneuerung erneuerung)
    {
        this.speicher = speicher;
        this.erneuerung = erneuerung;
        speicher.Geaendert += Melde;
    }

    public TokenNutzlast? Nutzlast => TokenNutzlast.Lies(speicher.Zugang);

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        if (!wiederhergestellt)
        {
            wiederhergestellt = true;
            if (speicher.Zugang is null) await erneuerung.Erneuere();
        }
        if (TokenNutzlast.Lies(speicher.Zugang) is not { } n) return Anonym;

        var identitaet = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, n.Sub.ToString()),
            new Claim(ClaimTypes.Name, n.Email),
            new Claim(ClaimTypes.Role, n.Role.ToString()),
        ], "fortissimo");
        return new AuthenticationState(new ClaimsPrincipal(identitaet));
    }

    public async Task Abmelden() => await speicher.Leere();

    private void Melde() => NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());

    public void Dispose() => speicher.Geaendert -= Melde;
}
