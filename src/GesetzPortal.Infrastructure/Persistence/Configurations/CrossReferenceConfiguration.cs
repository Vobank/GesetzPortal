using GesetzPortal.Core.Laws;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GesetzPortal.Infrastructure.Persistence.Configurations;

internal sealed class CrossReferenceConfiguration : IEntityTypeConfiguration<CrossReference>
{
    public void Configure(EntityTypeBuilder<CrossReference> b)
    {
        b.Property(x => x.RawText).HasMaxLength(500);
        b.Ignore(x => x.IsResolved);

        // "Какие нормы ссылаются на § 573?" — обратные ссылки для чтения и обучения
        b.HasIndex(x => x.TargetNormId);

        b.HasOne(x => x.TargetNorm)
            .WithMany()
            .HasForeignKey(x => x.TargetNormId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
