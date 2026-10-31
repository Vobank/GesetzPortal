using GesetzPortal.Core.Laws;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NpgsqlTypes;

namespace GesetzPortal.Infrastructure.Persistence.Configurations;

internal sealed class SubsectionConfiguration : IEntityTypeConfiguration<Subsection>
{
    /// <summary>Имя скрытой колонки полнотекстового поиска. Используется в запросах через EF.Property.</summary>
    public const string SearchVectorColumn = "SearchVector";

    public void Configure(EntityTypeBuilder<Subsection> b)
    {
        b.Property(x => x.Text).IsRequired();
        b.Property(x => x.Number).HasMaxLength(10);

        b.HasIndex(x => new { x.NormVersionId, x.Order });

        // Полнотекстовый поиск по-немецки: PostgreSQL сам приводит слова к основе
        // (Kündigung, Kündigungen, gekündigt …) и обновляет колонку при изменении текста.
        // Колонка скрытая (shadow), чтобы модель в Core не зависела от PostgreSQL.
        b.Property<NpgsqlTsVector>(SearchVectorColumn)
            .HasComputedColumnSql("to_tsvector('german', coalesce(\"Text\", ''))", stored: true);

        b.HasIndex(SearchVectorColumn).HasMethod("GIN");

        b.HasMany(x => x.OutgoingReferences)
            .WithOne(x => x.SourceSubsection)
            .HasForeignKey(x => x.SourceSubsectionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
