namespace GesetzPortal.Core.Laws;

/// <summary>
/// Отдельная норма: параграф (§ 535), статья (Art. 1), приложение (Anlage 2) или преамбула.
/// Сам текст хранится в версиях (<see cref="NormVersion"/>), потому что законы меняются.
/// </summary>
public sealed class Norm
{
    public int Id { get; set; }

    public int LawId { get; set; }
    public Law Law { get; set; } = null!;

    public int? StructureNodeId { get; set; }
    public StructureNode? StructureNode { get; set; }

    /// <summary>Номер документа на gesetze-im-internet.de (doknr), уникален и стабилен.</summary>
    public required string SourceId { get; set; }

    public NormKind Kind { get; set; } = NormKind.Section;

    /// <summary>Обозначение как в законе: "§ 535", "Art. 1", "Anlage 2".</summary>
    public required string Designation { get; set; }

    /// <summary>Номер для URL и поиска: "535", "535a", "1". Для преамбулы — null.</summary>
    public string? Number { get; set; }

    /// <summary>Заголовок нормы: "Inhalt und Hauptpflichten des Mietvertrags".</summary>
    public string? Title { get; set; }

    /// <summary>Порядок внутри закона.</summary>
    public int Order { get; set; }

    public List<NormVersion> Versions { get; } = [];

    /// <summary>Действующая сейчас редакция (у неё нет даты окончания).</summary>
    public NormVersion? CurrentVersion => Versions.FirstOrDefault(v => v.ValidTo is null);

    /// <summary>Редакция, действовавшая на указанную дату.</summary>
    public NormVersion? VersionAt(DateOnly date) =>
        Versions.FirstOrDefault(v => v.ValidFrom <= date && (v.ValidTo is null || v.ValidTo >= date));
}

public enum NormKind
{
    /// <summary>§ — Paragraph</summary>
    Section,
    /// <summary>Art. — Artikel</summary>
    Article,
    /// <summary>Anlage</summary>
    Annex,
    /// <summary>Eingangsformel, Präambel</summary>
    Preamble,
    Other
}
