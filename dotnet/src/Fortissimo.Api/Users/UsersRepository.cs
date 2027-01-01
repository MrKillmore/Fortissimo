using Fortissimo.Api.Common;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Users;

public sealed class UsersRepository(FortissimoDbContext db)
{
    public Task<User?> FindByEmail(string email) => db.Users.SingleOrDefaultAsync(u => u.Email == email);
    public Task<User?> FindById(int id) => db.Users.SingleOrDefaultAsync(u => u.Id == id);

    public async Task SetPassword(int id, string passwordHash, bool mussPasswortAendern)
    {
        var betroffen = await db.Users.Where(u => u.Id == id).ExecuteUpdateAsync(s => s
            .SetProperty(u => u.PasswordHash, passwordHash)
            .SetProperty(u => u.MussPasswortAendern, mussPasswortAendern)
            .SetProperty(u => u.TokenVersion, u => u.TokenVersion + 1));
        if (betroffen == 0) throw new DbUpdateConcurrencyException("User nicht gefunden");
    }

    public Task<List<User>> FindAll() => db.Users.AsNoTracking().Include(u => u.Mitglied).OrderBy(u => u.Email).ToListAsync();

    public Task<User?> FindByIdMitMitglied(int id) => db.Users.AsNoTracking().Include(u => u.Mitglied).SingleOrDefaultAsync(u => u.Id == id);

    public async Task<User> Create(string email, string passwordHash, Role role)
    {
        var u = new User { Email = email, PasswordHash = passwordHash, Role = role, MussPasswortAendern = true };
        db.Users.Add(u);
        await db.SaveChangesAsync();
        return u;
    }

    public async Task Update(int id, string? email, Role? role, bool? aktiv)
    {
        var u = await db.Users.SingleOrDefaultAsync(x => x.Id == id) ?? throw HttpFehler.NichtGefunden($"Benutzer {id} existiert nicht");
        if (email is not null) u.Email = email;
        if (role is not null) u.Role = role.Value;
        if (aktiv is not null) u.Aktiv = aktiv.Value;
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Löscht das Konto samt allem, was ohne es keinen Sinn ergibt.
    ///
    /// **Die Reihenfolge ist nicht beliebig.** Die Datenbank regelt vier der fünf
    /// Fremdschlüssel selbst: `Mitglied.userId`, `Dateianhang.hochgeladenVonUserId` und
    /// `Nachricht.erstelltVonUserId` stehen auf SET NULL - Mitglied, Datei und verschickte
    /// Nachricht bleiben also, nur der Bezug fällt weg -, und `PushAbo` auf CASCADE.
    /// `PasswordResetToken` dagegen steht auf **RESTRICT** und blockiert das Löschen.
    ///
    /// Die Token werden deshalb hier von Hand entfernt, statt die Regel per Migration auf
    /// CASCADE zu ziehen: RESTRICT ist ein sinnvoller Schutz davor, dass anderswo
    /// versehentlich ein Konto verschwindet, an dem noch offene Zugangslinks hängen. Wer
    /// hier löscht, tut es ausdrücklich.
    /// </summary>
    /// In einer Transaktionsklammer, wie die uebrigen mehrstufigen Loeschungen: Bricht es
    /// zwischen den beiden Befehlen ab, waeren sonst die Token weg und der Benutzer da.
    /// Harmlos fuer sich - Token sind kurzlebig -, aber es ist dieselbe Aufgabe wie
    /// anderswo, und sie war hier anders geloest (Befund D-8).
    public async Task Delete(int id)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.PasswordResetTokens.Where(t => t.UserId == id).ExecuteDeleteAsync();
        await db.Users.Where(u => u.Id == id).ExecuteDeleteAsync();
        await tx.CommitAsync();
    }

    public Task<int> ZaehleAktiveAdministratoren() => db.Users.CountAsync(u => u.Role == Role.ADMINISTRATOR && u.Aktiv);
}
