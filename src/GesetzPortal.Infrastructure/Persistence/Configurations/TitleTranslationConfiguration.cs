using GesetzPortal.Core.Translation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GesetzPortal.Infrastructure.Persistence.Configurations;

internal sealed class TitleTranslationConfiguration : IEntityTypeConfiguration<TitleTranslation>
{
    public void Configure(EntityTypeBuilder<TitleTranslation> b)
    {
        b.Property(x => x.LanguageCode).HasMaxLength(10);
        b.Property(x => x.SourceHash).HasMaxLength(64).IsFixedLength();
        b.Property(x => x.Model).HasMaxLength(100);
        b.Property(x => x.LawSlug).HasMaxLength(100).HasDefaultValue("");
        // Один перевод на немецкий текст, язык и закон ("" — общий для всех законов)
        b.HasIndex(x => new { x.LanguageCode, x.SourceHash, x.LawSlug }).IsUnique();
    }
}
