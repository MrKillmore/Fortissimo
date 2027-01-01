using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class PasswordResetTokenKonfiguration : IEntityTypeConfiguration<PasswordResetToken>
{
    public void Configure(EntityTypeBuilder<PasswordResetToken> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => e.TokenHash, "PasswordResetToken_tokenHash_key").IsUnique();

        entity.Property(e => e.CreatedAt)
            .HasDefaultValueSql(Konventionen.ZeitstempelKonvention.JetztUtc);
        entity.Property(e => e.ExpiresAt);
        entity.Property(e => e.UsedAt);

        entity.HasOne(d => d.User).WithMany(p => p.PasswordResetToken)
            .HasForeignKey(d => d.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
