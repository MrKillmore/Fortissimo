using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class DateianhangKonfiguration : IEntityTypeConfiguration<Dateianhang>
{
    public void Configure(EntityTypeBuilder<Dateianhang> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => e.StorageKey, "Dateianhang_storageKey_key").IsUnique();

        entity.Property(e => e.HochgeladenAm)
            .HasDefaultValueSql(Konventionen.ZeitstempelKonvention.JetztUtc);

        entity.HasOne(d => d.HochgeladenVonUser).WithMany(p => p.Dateianhang)
            .HasForeignKey(d => d.HochgeladenVonUserId)
            .OnDelete(DeleteBehavior.SetNull);

        entity.HasOne(d => d.Kategorie).WithMany(p => p.Dateianhang)
            .HasForeignKey(d => d.KategorieId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
