using GesetzPortal.Core.Laws;

namespace GesetzPortal.Core.Glossary;

/// <summary>
/// Немецкий юридический термин: Kündigung, Widerspruch, Aufenthaltstitel …
/// ИИ обязан переводить термины только по этому глоссарию, а не придумывать перевод
/// каждый раз заново: так ответы звучат профессионально и единообразно на всех языках.
/// </summary>
public sealed class LegalTerm
{
    public int Id { get; set; }

    /// <summary>Термин на немецком в начальной форме: "Kündigung".</summary>
    public required string Term { get; set; }

    /// <summary>Для URL: "kuendigung".</summary>
    public required string Slug { get; set; }

    /// <summary>Краткое определение на немецком.</summary>
    public string? Definition { get; set; }

    /// <summary>Основная норма, где термин определён или регулируется.</summary>
    public int? PrimaryNormId { get; set; }
    public Norm? PrimaryNorm { get; set; }

    public List<LegalTermTranslation> Translations { get; } = [];

    /// <summary>Разговорные, устаревшие и иноязычные слова для этого термина (словарь синонимов, Q14).</summary>
    public List<LegalTermAlias> Aliases { get; } = [];

    /// <summary>Нормы, которые поиск добавляет, когда в вопросе встретилось слово из <see cref="Aliases"/>.</summary>
    public List<LegalTermNorm> Norms { get; } = [];
}

/// <summary>Перевод термина на один язык сайта.</summary>
public sealed class LegalTermTranslation
{
    public int Id { get; set; }

    public int LegalTermId { get; set; }
    public LegalTerm LegalTerm { get; set; } = null!;

    /// <summary>Код языка из <see cref="Localization.SupportedLanguages"/>: "ru", "uk", "tr" …</summary>
    public required string LanguageCode { get; set; }

    /// <summary>Перевод: "расторжение договора".</summary>
    public required string Translation { get; set; }

    /// <summary>Пояснение для читателя, если прямого аналога нет.</summary>
    public string? Explanation { get; set; }

    /// <summary>Перевод проверен человеком. Непроверенные помечаются в интерфейсе.</summary>
    public bool IsReviewed { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
