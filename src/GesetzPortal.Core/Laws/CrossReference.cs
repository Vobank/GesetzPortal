namespace GesetzPortal.Core.Laws;

/// <summary>
/// Ссылка из абзаца на другую норму: "nach § 573 Abs. 2", "§ 242 BGB",
/// "§ 129b des Strafgesetzbuches". Нужна для переходов при чтении и для режима обучения.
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

    /// <summary>§ или Artikel. Ссылка на "Artikel 4" никогда не связывается с "§ 4".</summary>
    public NormKind TargetKind { get; set; } = NormKind.Section;

    /// <summary>Сокращение закона из ссылки: "BGB", "SGB 2".</summary>
    public string? TargetLawAbbreviation { get; set; }

    /// <summary>Полное название закона из ссылки, как в тексте: "Strafgesetzbuches", "Bürgerlichen Gesetzbuchs".</summary>
    public string? TargetLawName { get; set; }

    /// <summary>
    /// Ссылка на акт вне федерального права Германии (регламент или директива ЕС и т. п.).
    /// Такие ссылки не связываются с нормами в базе.
    /// </summary>
    public bool IsExternal { get; set; }

    /// <summary>Номер нормы из ссылки: "573", "573a".</summary>
    public required string TargetNormNumber { get; set; }

    /// <summary>Номер абзаца из ссылки, если указан: "2", "2a".</summary>
    public string? TargetSubsectionNumber { get; set; }

    /// <summary>
    /// Ссылка — конец диапазона ("§§ 535 bis 548" → эта ссылка на 548): номер начала ("535").
    /// Нормы между концами распознавание добавляет отдельными ссылками (<see cref="IsRangeMember"/>).
    /// </summary>
    public string? RangeStartNumber { get; set; }

    /// <summary>
    /// Ссылка добавлена разворотом диапазона: норма между концами ("§ 536a" в "§§ 535 bis 548").
    /// Её номера в тексте нет — в тексте нормы ссылкой не подсвечивается, но считается в обратных ссылках.
    /// </summary>
    public bool IsRangeMember { get; set; }

    /// <summary>Распознанная норма. null — пока не найдена (например, закон ещё не импортирован).</summary>
    public int? TargetNormId { get; set; }
    public Norm? TargetNorm { get; set; }

    /// <summary>Ссылка внутри того же закона: ни сокращения, ни названия, ни внешнего акта.</summary>
    public bool IsInternal => TargetLawAbbreviation is null && TargetLawName is null && !IsExternal;

    public bool IsResolved => TargetNormId is not null;
}
