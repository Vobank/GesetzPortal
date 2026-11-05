using GesetzPortal.Core.Feedback;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GesetzPortal.Infrastructure.Persistence.Configurations;

public sealed class ErrorReportConfiguration : IEntityTypeConfiguration<ErrorReport>
{
    public const int MaxTextLength = 2000;
    public const int MaxPathLength = 300;

    public void Configure(EntityTypeBuilder<ErrorReport> b)
    {
        b.Property(x => x.LanguageCode).HasMaxLength(10);
        b.Property(x => x.PagePath).HasMaxLength(MaxPathLength);
        b.Property(x => x.Text).HasMaxLength(MaxTextLength);
        b.HasIndex(x => x.CreatedAt);
        b.HasIndex(x => x.PagePath);
    }
}
