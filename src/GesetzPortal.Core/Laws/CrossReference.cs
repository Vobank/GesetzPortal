namespace GesetzPortal.Core.Laws;

/// <summary>
/// Ссылка из абзаца на другую норму: "nach § 573 Abs. 2" или "§ 242 BGB".
/// Нужна для переходов при чтении и для режима обучения (граф связей между нормами).
/// Цель может быть ещё не распознана: тогда заполнен только <see cref="RawText"/>.
/// </summary>
public sealed class CrossReference
{
    public long Id { get; set; }

    public long SourceSubsectionId { get; set; }
    public Subsection SourceSubsection { get; set; } = null!;

    /// <summary>Текст ссылки как в законе: "§ 573 Abs. 2".</summary>
    public required string RawText { get; set; }

    public int? TargetNormId { get; set; }
    public Norm? TargetNorm { get; set; }

    /// <summary>Номер абзаца в целевой норме, если указан.</summary>
    public int? TargetSubsectionNumber { get; set; }

    public bool IsResolved => TargetNormId is not null;
}
