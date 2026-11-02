using GesetzPortal.Core.Laws;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GesetzPortal.Infrastructure.Persistence.Configurations;

internal sealed class LawConfiguration : IEntityTypeConfiguration<Law>
{
    public void Configure(EntityTypeBuilder<Law> b)
    {
        b.Property(x => x.Slug).HasMaxLength(100);
        b.Property(x => x.SourceSlug).HasMaxLength(100);
        b.Property(x => x.Abbreviation).HasMaxLength(100);
        b.Property(x => x.OfficialAbbreviation).HasMaxLength(100);
        b.Property(x => x.Title).HasMaxLength(2000);
        b.Property(x => x.ShortTitle).HasMaxLength(1000);
        b.Property(x => x.PublicationReference).HasMaxLength(500);
        b.Property(x => x.StatusNote).HasMaxLength(4000);
        b.Property(x => x.SourceHash).HasMaxLength(64).IsFixedLength();

        // Перечисления храним строками: база читается без справочника и не ломается при добавлении значений
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.Area).HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.AreaSource).HasConversion<string>().HasMaxLength(20);

        b.HasIndex(x => x.Slug).IsUnique();
        b.HasIndex(x => x.SourceSlug).IsUnique();
        b.HasIndex(x => x.Abbreviation);
        b.HasIndex(x => x.Area);

        b.HasMany(x => x.StructureNodes).WithOne(x => x.Law).HasForeignKey(x => x.LawId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Norms).WithOne(x => x.Law).HasForeignKey(x => x.LawId).OnDelete(DeleteBehavior.Cascade);
    }
}
