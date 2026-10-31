namespace GesetzPortal.Core.Laws;

/// <summary>
/// Абзац нормы (Absatz): "(1) Durch den Mietvertrag wird der Vermieter verpflichtet …".
/// Это основная единица для поиска и для цитирования в ответах консультации.
/// </summary>
public sealed class Subsection
{
    public long Id { get; set; }

    public int NormVersionId { get; set; }
    public NormVersion NormVersion { get; set; } = null!;

    /// <summary>
    /// Номер абзаца: "1" для "(1)", "1a" для "(1a)". Строка, потому что вставленные
    /// абзацы с буквами в немецких законах обычны. null — у нормы нет нумерованных абзацев.
    /// </summary>
    public string? Number { get; set; }

    /// <summary>Порядок внутри редакции.</summary>
    public int Order { get; set; }

    /// <summary>Чистый текст без разметки: для поиска и для ИИ.</summary>
    public required string Text { get; set; }

    /// <summary>Безопасный HTML для показа (списки, таблицы). null — показываем <see cref="Text"/>.</summary>
    public string? Html { get; set; }

    /// <summary>Ссылки из этого абзаца на другие нормы.</summary>
    public List<CrossReference> OutgoingReferences { get; } = [];
}
