using Fortissimo.Api.Auth;
using Fortissimo.Api.Common;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Users;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Users;

/// Benutzerkonten samt Verknuepfung zu einem Mitglied. Fachliche Festlegungen: Das eigene
/// Konto laesst sich weder deaktivieren noch in der Rolle aendern, und der letzte aktive
/// Administrator kann sich die Adminrechte nicht entziehen lassen.
///
/// Reihenfolge der Pruefungen: erst pruefen, dann schreiben - sonst bliebe beim Anlegen
/// ein verwaistes Konto zurueck, wenn die Mitglied-Verknuepfung abgelehnt wird.
public sealed class UsersService(UsersRepository repository, FortissimoDbContext db, Einladung einladung)
{
    public async Task<List<BenutzerDto>> FindAll()
    {
        var users = await repository.FindAll();
        return users.Select(OhneHash).ToList();
    }

    public async Task<BenutzerDto> FindById(int id)
    {
        var user = await repository.FindByIdMitMitglied(id) ?? throw HttpFehler.NichtGefunden($"Benutzer {id} existiert nicht");
        return OhneHash(user);
    }

    public async Task<BenutzerDto> Create(CreateUserDto dto)
    {
        if (dto.MitgliedId is not null)
            await PruefeMitgliedVerknuepfbar(dto.MitgliedId.Value, null);

        var passwordHash = BCrypt.Net.BCrypt.HashPassword(dto.Passwort, AuthService.BcryptRunden);
        // dto.Role ist zu diesem Zeitpunkt garantiert gesetzt: [Required] auf Role? laesst
        // sonst schon die Modellbindung mit 400 scheitern, bevor der Service ueberhaupt laeuft.
        var user = await repository.Create(dto.Email, passwordHash, dto.Role!.Value);

        if (dto.MitgliedId is not null)
            await VerknuepfeMitglied(dto.MitgliedId.Value, user.Id);

        // Zuletzt und bewusst ohne Fehlerbehandlung hier: `Einladung.Sende` wirft nicht.
        // Ein misslungener Versand darf das fertige Konto nicht wieder einreissen - es ist
        // angelegt, und die Einladung lässt sich über „Passwort zurücksetzen" nachholen.
        if (dto.EinladungSenden)
            await einladung.Sende(user.Id, user.Email);

        return await FindById(user.Id);
    }

    public async Task<BenutzerDto> Update(int id, UpdateUserDto dto, int aufruferId)
    {
        var bestehend = await repository.FindById(id) ?? throw HttpFehler.NichtGefunden($"Benutzer {id} existiert nicht");

        var wirdDeaktiviert = dto.Aktiv is { Gesetzt: true, Wert: false };
        var rolleAendertSich = dto.Role is { Gesetzt: true, Wert: not null } && dto.Role.Wert != bestehend.Role;

        if (id == aufruferId && wirdDeaktiviert)
            throw HttpFehler.Ungueltig("Das eigene Konto kann nicht deaktiviert werden");
        if (id == aufruferId && rolleAendertSich)
            throw HttpFehler.Ungueltig("Die eigene Rolle kann nicht geändert werden");

        var verliertAdminrechte = bestehend.Role == Role.ADMINISTRATOR && bestehend.Aktiv &&
            (wirdDeaktiviert || (rolleAendertSich && dto.Role.Wert != Role.ADMINISTRATOR));

        if (verliertAdminrechte)
        {
            var aktiveAdmins = await repository.ZaehleAktiveAdministratoren();
            if (aktiveAdmins <= 1)
                throw HttpFehler.Ungueltig("Der letzte aktive Administrator kann nicht deaktiviert oder herabgestuft werden");
        }

        // Erst pruefen, dann loesen: sonst waere die bisherige Verknuepfung bereits weg,
        // wenn die neue abgelehnt wird.
        if (dto.MitgliedId is { Gesetzt: true, Wert: not null })
            await PruefeMitgliedVerknuepfbar(dto.MitgliedId.Wert.Value, id);

        await repository.Update(id, dto.Email.Gesetzt ? dto.Email.Wert : null, dto.Role.Gesetzt ? dto.Role.Wert : null, dto.Aktiv.Gesetzt ? dto.Aktiv.Wert : null);

        if (dto.MitgliedId.Gesetzt)
        {
            await LoeseBisherigeVerknuepfung(id);
            if (dto.MitgliedId.Wert is not null)
                await VerknuepfeMitglied(dto.MitgliedId.Wert.Value, id);
        }

        return await FindById(id);
    }

    /// <summary>
    /// Löscht ein Benutzerkonto. **Fachlich unkritisch** (Nutzer am 2026-09-16: „das ist
    /// auch unkritisch, weil keine mitgliedsdaten davon betroffen sind") - das Mitglied
    /// bleibt, es verliert nur seinen Zugang.
    ///
    /// Dieselben zwei Sperren wie beim Deaktivieren, aus denselben Gründen: Wer sein
    /// eigenes Konto löscht, sperrt sich mitten im Vorgang selbst aus; und ohne den
    /// letzten Administrator käme niemand mehr an die Benutzerverwaltung heran.
    /// </summary>
    /// <returns>Die E-Mail des gelöschten Kontos - der Aufrufer braucht sie fürs Protokoll,
    /// danach gibt es sie nicht mehr.</returns>
    public async Task<string> Delete(int id, int aufruferId)
    {
        var bestehend = await repository.FindById(id) ?? throw HttpFehler.NichtGefunden($"Benutzer {id} existiert nicht");

        if (id == aufruferId)
            throw HttpFehler.Ungueltig("Das eigene Konto kann nicht gelöscht werden");

        if (bestehend.Role == Role.ADMINISTRATOR && bestehend.Aktiv)
        {
            var aktiveAdmins = await repository.ZaehleAktiveAdministratoren();
            if (aktiveAdmins <= 1)
                throw HttpFehler.Ungueltig("Der letzte aktive Administrator kann nicht gelöscht werden");
        }

        // Erst die Verknüpfung lösen, dann löschen: Die Datenbank setzt `Mitglied.userId`
        // zwar selbst auf NULL (SET NULL), aber eine im selben DbContext bereits verfolgte
        // Mitglied-Instanz behielte ihren alten Wert - dieselbe Falle, die weiter unten bei
        // VerknuepfeMitglied beschrieben ist.
        await LoeseBisherigeVerknuepfung(id);
        await repository.Delete(id);
        return bestehend.Email;
    }

    public async Task<BenutzerDto> SetPassword(int id, SetPasswordDto dto)
    {
        var user = await repository.FindById(id) ?? throw HttpFehler.NichtGefunden($"Benutzer {id} existiert nicht");
        var passwordHash = BCrypt.Net.BCrypt.HashPassword(dto.Passwort, AuthService.BcryptRunden);
        await repository.SetPassword(id, passwordHash, true);

        if (dto.EinladungSenden)
            await einladung.Sende(id, user.Email);

        return await FindById(id);
    }

    /// Prueft, ob das Mitglied existiert und noch keinem anderen Benutzer gehoert.
    /// `userId` ist der Benutzer, dem es zugeordnet werden soll - beim Anlegen `null`,
    /// weil dann noch keine Id existiert und das Mitglied folglich frei sein muss.
    private async Task PruefeMitgliedVerknuepfbar(int mitgliedId, int? userId)
    {
        var mitglied = await db.Mitglieder.AsNoTracking().SingleOrDefaultAsync(m => m.Id == mitgliedId);
        if (mitglied is null) throw HttpFehler.Ungueltig($"Mitglied {mitgliedId} existiert nicht");
        if (mitglied.UserId is not null && mitglied.UserId != userId)
            throw HttpFehler.Ungueltig($"Mitglied {mitgliedId} ist bereits einem anderen Benutzer zugeordnet");
    }

    // Bewusst kein ExecuteUpdateAsync: Das umgeht den Change Tracker, eine im selben
    // DbContext bereits verfolgte Mitglied-Instanz behielte ihren veralteten UserId-Wert,
    // und eine getrackte Folgeabfrage bekaeme sie ueber die Identity Map zurueck.
    private async Task VerknuepfeMitglied(int mitgliedId, int userId)
    {
        var mitglied = await db.Mitglieder.SingleAsync(m => m.Id == mitgliedId);
        mitglied.UserId = userId;
        await db.SaveChangesAsync();
    }

    private async Task LoeseBisherigeVerknuepfung(int userId)
    {
        var bisherige = await db.Mitglieder.Where(m => m.UserId == userId).ToListAsync();
        if (bisherige.Count == 0) return;
        foreach (var m in bisherige) m.UserId = null;
        await db.SaveChangesAsync();
    }

    private static BenutzerDto OhneHash(User u) => new(
        u.Id, u.Email, u.Role, u.Aktiv, u.MussPasswortAendern, u.TokenVersion, u.CreatedAt,
        u.Mitglied is null ? null : new MitgliedKurzDto(u.Mitglied.Id, u.Mitglied.Vorname, u.Mitglied.Nachname));
}
