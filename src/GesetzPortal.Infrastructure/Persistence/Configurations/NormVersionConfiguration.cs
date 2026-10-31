using GesetzPortal.Core.Laws;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GesetzPortal.Infrastructure.Persistence.Configurations;

internal sealed class NormVersionConfiguration : IEntityTypeConfiguration<NormVersion>
{
    public void Configure(EntityTypeBuilder<NormVersion> b)
    {
        b.Property(x => x.ContentHash).HasMaxLength(64).IsFixedLength();
        b.Ignore(x => x.IsCurrent);

        // У каждой нормы может быть только одна действующая редакция — это гарантирует сама база
        b.HasIndex(x => x.NormId)
            .IsUnique()
            .HasFilter("\"ValidTo\" IS NULL")
            .HasDatabaseName("IX_NormVersions_NormId_Current");

        b.HasIndex(x => new { x.NormId, x.ValidFrom });

        b.HasMany(x => x.Subsections)
            .WithOne(x => x.NormVersion)
            .HasForeignKey(x => x.NormVersionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
