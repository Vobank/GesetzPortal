namespace GesetzPortal.Core.Laws;

/// <summary>
/// Ссылка из абзаца на другую норму: "nach § 573 Abs. 2" или "§ 242 BGB".
/// Нужна для переходов при чтении и для режима обучения (граф связей между нормами).
/// Цель распознаётся отдельным проходом, когда нужный закон уже есть в базе;
/// до этого заполнены только текст и разобранные части ссылки.
/// </summary>
public sealed class CrossReference
{
    public long Id { get; set; }

    public long SourceSubsectionId { get; set; }
    public Subsection SourceSubsection { get; set; } = null!;

    /// <summary>Текст ссылки как в законе: "§ 573 Abs. 2".</summary>
    public required string RawText { get; set; }

    /// <summary>Сокращение закона из ссылки ("BGB"). null — ссылка внутри того же закона.</summary>
    public string? TargetLawAbbreviation { get; set; }

    /// <summary>Номер нормы из ссылки: "573", "573a".</summary>
    public required string TargetNormNumber { get; set; }

    /// <summary>Номер абзаца из ссылки, если указан: "2", "2a".</summary>
    public string? TargetSubsectionNumber { get; set; }

    /// <summary>Распознанная норма. null — пока не найдена (например, закон ещё не импортирован).</summary>
    public int? TargetNormId { get; set; }
    public Norm? TargetNorm { get; set; }

    public bool IsResolved => TargetNormId is not null;
}
