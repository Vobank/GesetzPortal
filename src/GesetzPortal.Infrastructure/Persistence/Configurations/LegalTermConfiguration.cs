using GesetzPortal.Core.Glossary;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GesetzPortal.Infrastructure.Persistence.Configurations;

internal sealed class LegalTermConfiguration : IEntityTypeConfiguration<LegalTerm>
{
    public void Configure(EntityTypeBuilder<LegalTerm> b)
    {
        b.Property(x => x.Term).HasMaxLength(300);
        b.Property(x => x.Slug).HasMaxLength(300);
        b.Property(x => x.Definition).HasMaxLength(4000);

        b.HasIndex(x => x.Term).IsUnique();
        b.HasIndex(x => x.Slug).IsUnique();

        b.HasOne(x => x.PrimaryNorm)
            .WithMany()
            .HasForeignKey(x => x.PrimaryNormId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasMany(x => x.Translations)
            .WithOne(x => x.LegalTerm)
            .HasForeignKey(x => x.LegalTermId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class LegalTermTranslationConfiguration : IEntityTypeConfiguration<LegalTermTranslation>
{
    public void Configure(EntityTypeBuilder<LegalTermTranslation> b)
    {
        b.Property(x => x.LanguageCode).HasMaxLength(10);
        b.Property(x => x.Translation).HasMaxLength(500);
        b.Property(x => x.Explanation).HasMaxLength(4000);

        // Один перевод термина на каждый язык
        b.HasIndex(x => new { x.LegalTermId, x.LanguageCode }).IsUnique();
        b.HasIndex(x => x.LanguageCode);
    }
}
