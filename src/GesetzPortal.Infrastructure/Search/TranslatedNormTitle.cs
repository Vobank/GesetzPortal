using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NpgsqlTypes;
using Pgvector;

namespace GesetzPortal.Infrastructure.Search;

/// <summary>
/// «Паспорт» нормы на языке интерфейса для поиска (решение владельца 03.11.2026, S14a): переведённые название закона,
/// ближайший раздел оглавления и заголовок нормы одной строкой — «Гражданское уложение › Договор найма жилого
/// помещения › Ординарное расторжение наймодателем». Поиск по нему идёт и по словам (русский словарь PostgreSQL), и по
/// смыслу (вектор bge-m3) — без передачи вопроса третьим лицам: так русский вопрос находит норму, даже если немецкий
/// текст далёк по словам. Это поисковый индекс, а не часть закона: строится из <c>TitleTranslations</c>.
/// </summary>
public sealed class TranslatedNormTitle
{
    public int NormId { get; set; }

    /// <summary>Язык перевода: "ru".</summary>
    public required string LanguageCode { get; set; }

    /// <summary>«Закон › раздел › заголовок» на языке перевода.</summary>
    public required string Text { get; set; }

    /// <summary>SHA-256 текста: изменился перевод или раздел — строка и вектор пересчитываются.</summary>
    public required string SourceHash { get; set; }

    /// <summary>Модель вектора; null — вектор ещё не посчитан.</summary>
    public string? Model { get; set; }

    public Vector? Embedding { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

internal sealed class TranslatedNormTitleConfiguration : IEntityTypeConfiguration<TranslatedNormTitle>
{
    public const string SearchVectorColumn = "SearchVector";

    public void Configure(EntityTypeBuilder<TranslatedNormTitle> b)
    {
        b.HasKey(x => new { x.NormId, x.LanguageCode });
        b.Property(x => x.LanguageCode).HasMaxLength(10);
        b.Property(x => x.SourceHash).HasMaxLength(64).IsFixedLength();
        b.Property(x => x.Model).HasMaxLength(200);
        b.Property(x => x.Embedding).HasColumnType($"vector({SubsectionEmbedding.Dimensions})");

        // По словам: русский словарь PostgreSQL (основы слов); для других языков — без основ
        b.Property<NpgsqlTsVector>(SearchVectorColumn)
            .HasComputedColumnSql(
                "to_tsvector(CASE WHEN \"LanguageCode\" = 'ru' THEN 'russian'::regconfig ELSE 'simple'::regconfig END, coalesce(\"Text\", ''))",
                stored: true);
        b.HasIndex(SearchVectorColumn).HasMethod("GIN");

        b.HasIndex(x => x.Embedding).HasMethod("hnsw").HasOperators("vector_cosine_ops");

        b.HasOne<GesetzPortal.Core.Laws.Norm>().WithMany().HasForeignKey(x => x.NormId).OnDelete(DeleteBehavior.Cascade);
    }
}
