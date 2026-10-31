using GesetzPortal.Core.Laws;
using Pgvector;

namespace GesetzPortal.Infrastructure.Search;

/// <summary>
/// Смысловой «отпечаток» абзаца (вектор) для поиска по смыслу на любом языке.
/// Хранится отдельно от абзаца: это поисковый индекс, а не часть закона.
/// При смене модели эмбеддингов таблицу можно пересчитать, не трогая сами законы.
/// </summary>
public sealed class SubsectionEmbedding
{
    /// <summary>Размерность векторов. Должна совпадать с выбранной моделью эмбеддингов.</summary>
    public const int Dimensions = 1024;

    public long SubsectionId { get; set; }
    public Subsection Subsection { get; set; } = null!;

    /// <summary>Какой моделью посчитан вектор: при смене модели устаревшие пересчитываются.</summary>
    public required string Model { get; set; }

    public required Vector Embedding { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
