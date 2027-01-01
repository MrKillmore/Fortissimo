using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class UserKonfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => e.Email, "User_email_key").IsUnique();

        entity.Property(e => e.Aktiv)
            .HasDefaultValue(true)
            .HasSentinel(true);
        entity.Property(e => e.CreatedAt)
            .HasDefaultValueSql(Konventionen.ZeitstempelKonvention.JetztUtc);
        entity.Property(e => e.MussPasswortAendern)
            .HasDefaultValue(false);
        entity.Property(e => e.TokenVersion)
            .HasDefaultValue(0);
    }
}
