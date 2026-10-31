namespace GesetzPortal.Core.Laws;

/// <summary>
/// Редакция нормы с периодом действия. При изменении текста старая редакция
/// получает <see cref="ValidTo"/>, а новая добавляется рядом — история не теряется.
/// </summary>
public sealed class NormVersion
{
    public int Id { get; set; }

    public int NormId { get; set; }
    public Norm Norm { get; set; } = null!;

    /// <summary>С какой даты действует (включительно).</summary>
    public DateOnly ValidFrom { get; set; }

    /// <summary>По какую дату действовала (включительно). null — действует сейчас.</summary>
    public DateOnly? ValidTo { get; set; }

    /// <summary>Норма отменена: в законе осталось только "(weggefallen)".</summary>
    public bool IsRepealed { get; set; }

    /// <summary>SHA-256 нормализованного текста: по нему импорт понимает, изменилась ли норма.</summary>
    public required string ContentHash { get; set; }

    public DateTimeOffset ImportedAt { get; set; }

    public List<Subsection> Subsections { get; } = [];

    public bool IsCurrent => ValidTo is null;
}
