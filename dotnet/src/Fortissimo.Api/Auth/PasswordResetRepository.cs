using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Auth;

public sealed class PasswordResetRepository(FortissimoDbContext db)
{
    public async Task Create(int userId, string tokenHash, DateTime expiresAt)
    {
        db.PasswordResetTokens.Add(new PasswordResetToken { UserId = userId, TokenHash = tokenHash, ExpiresAt = expiresAt, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
    }

    public Task<PasswordResetToken?> FindByHash(string tokenHash) => db.PasswordResetTokens.SingleOrDefaultAsync(t => t.TokenHash == tokenHash);

    /// Entwertet alle offenen Token eines Kontos - auch den gerade eingeloesten.
    public Task EntwerteAlleOffenen(int userId) =>
        db.PasswordResetTokens.Where(t => t.UserId == userId && t.UsedAt == null).ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, DateTime.UtcNow));
}
