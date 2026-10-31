using GesetzPortal.Core.Laws;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GesetzPortal.Infrastructure.Persistence.Configurations;

internal sealed class StructureNodeConfiguration : IEntityTypeConfiguration<StructureNode>
{
    public void Configure(EntityTypeBuilder<StructureNode> b)
    {
        b.Property(x => x.Code).HasMaxLength(50);
        b.Property(x => x.Designation).HasMaxLength(500);
        b.Property(x => x.Title).HasMaxLength(2000);

        b.HasIndex(x => new { x.LawId, x.Order });

        // Дерево оглавления. Удаление идёт через закон, поэтому здесь без каскада.
        b.HasOne(x => x.Parent)
            .WithMany(x => x.Children)
            .HasForeignKey(x => x.ParentId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasMany(x => x.Norms)
            .WithOne(x => x.StructureNode)
            .HasForeignKey(x => x.StructureNodeId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
