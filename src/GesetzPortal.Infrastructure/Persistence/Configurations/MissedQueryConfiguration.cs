using GesetzPortal.Core.Feedback;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GesetzPortal.Infrastructure.Persistence.Configurations;

public sealed class MissedQueryConfiguration : IEntityTypeConfiguration<MissedQuery>
{
    public const int MaxTextLength = 1000;
    public const int MaxNormsLength = 600;
    public const int CodeLength = 8;

    public void Configure(EntityTypeBuilder<MissedQuery> b)
    {
        b.Property(x => x.Text).HasMaxLength(MaxTextLength);
        b.Property(x => x.LanguageCode).HasMaxLength(10);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.ShownNorms).HasMaxLength(MaxNormsLength);
        b.Property(x => x.DeleteCode).HasMaxLength(CodeLength);
        b.HasIndex(x => x.DeleteCode).IsUnique();
        b.HasIndex(x => x.CreatedAt);
    }
}
