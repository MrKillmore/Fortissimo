using Fortissimo.Api.Common;
using Fortissimo.Api.Users;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Api.Auth;

/// Prueft bei **jeder** Anfrage, ob der Zugriffstoken noch zum Konto passt.
///
/// Ein JWT traegt seine Gueltigkeit in sich: Signatur und Ablaufzeit, sonst nichts. Ohne
/// diese Wache gaelte ein einmal ausgestellter Zugriffstoken volle 15 Minuten weiter -
/// auch nachdem das Passwort gewechselt oder das Konto abgeschaltet wurde. Geprueft wurde
/// beides bis v3.1.8 nur beim Erneuern (`AuthService.Refresh`), und das geschieht
/// fruehestens, wenn der alte Token ablaeuft.
///
/// **Der Fall, der das noetig macht** (Wunsch des Nutzers vom 2026-09-15: „beim
/// passwortwechsel sollte das token automatisch erloeschen und der anwender zur
/// neuanmeldung gezwungen werden"): Wer sein Passwort auf einem Geraet wechselt, arbeitete
/// auf einem zweiten bis zu 15 Minuten weiter. Wer einen Token abgegriffen hatte, ebenso.
///
/// **Die Kosten**: eine Abfrage je Anfrage. Bei dreizehn Benutzern und einem Verein ist
/// das nicht messbar - dieselbe Anfrage laedt anschliessend ohnehin Mitglieder, Termine
/// oder Stammdaten. Die 15 Minuten Laufzeit bleiben: Sie zu kuerzen waere die halbe Loesung
/// mit mehr Erneuerungslast.
public static class Tokenwache
{
    public static async Task Pruefe(TokenValidatedContext ctx)
    {
        // Die Nutzlast kommt aus dem Token - sie ist an dieser Stelle bereits
        // kryptografisch geprueft, nur eben nicht gegen den heutigen Kontostand.
        var nutzlast = ctx.Principal!.Nutzlast();
        var users = ctx.HttpContext.RequestServices.GetRequiredService<UsersRepository>();
        var user = await users.FindById(nutzlast.Sub);

        if (user is null) { ctx.Fail("Konto gibt es nicht mehr"); return; }

        // Ein abgeschaltetes Konto verliert den Zugriff sofort statt erst beim Erneuern.
        if (!user.Aktiv) { ctx.Fail("Konto ist deaktiviert"); return; }

        // Der Kern: `SetPassword` erhoeht die TokenVersion. Jeder vorher ausgestellte
        // Token traegt damit eine kleinere und faellt hier durch - auf jedem Geraet.
        if (user.TokenVersion != nutzlast.TokenVersion) ctx.Fail("Token ist nicht mehr gültig");
    }
}
