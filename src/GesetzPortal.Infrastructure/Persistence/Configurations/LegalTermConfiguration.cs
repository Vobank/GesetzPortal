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

internal sealed class LegalTermAliasConfiguration : IEntityTypeConfiguration<LegalTermAlias>
{
    public void Configure(EntityTypeBuilder<LegalTermAlias> b)
    {
        b.Property(x => x.Text).HasMaxLength(200);
        b.Property(x => x.LanguageCode).HasMaxLength(10);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Note).HasMaxLength(1000);

        b.HasOne(x => x.LegalTerm)
            .WithMany(x => x.Aliases)
            .HasForeignKey(x => x.LegalTermId)
            .OnDelete(DeleteBehavior.Cascade);

        // Одно и то же слово на одном языке — у одного термина
        b.HasIndex(x => new { x.Text, x.LanguageCode }).IsUnique();
    }
}

internal sealed class LegalTermNormConfiguration : IEntityTypeConfiguration<LegalTermNorm>
{
    public void Configure(EntityTypeBuilder<LegalTermNorm> b)
    {
        b.HasKey(x => new { x.LegalTermId, x.NormId });

        b.HasOne(x => x.LegalTerm)
            .WithMany(x => x.Norms)
            .HasForeignKey(x => x.LegalTermId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne(x => x.Norm)
            .WithMany()
            .HasForeignKey(x => x.NormId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
