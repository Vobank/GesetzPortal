using GesetzPortal.Core.Laws;

namespace GesetzPortal.Core.Glossary;

/// <summary>Чем слово из вопроса отличается от официального термина.</summary>
public enum AliasKind
{
    /// <summary>Разговорное слово, которого нет в законе: «Mietminderung», «Schwarzfahren».</summary>
    Colloquial,
    /// <summary>Прежнее официальное название: «Hartz IV», «Bürgergeld».</summary>
    Outdated,
    /// <summary>Сокращение: «ALG II».</summary>
    Abbreviation,
    /// <summary>То же понятие на другом языке, как его пишут посетители: «вид на жительство».</summary>
    Translation,
    /// <summary>
    /// Официальное слово, которым называют больше, чем оно значит: «Aufenthaltserlaubnis» вместо любого
    /// разрешения на пребывание. Не заменяется, а добавляет соседние нормы.
    /// </summary>
    Broader,
}

/// <summary>
/// Слово, которым посетитель называет юридическое понятие (словарь синонимов, решение Q14).
/// Поиск находит его в вопросе и добавляет нормы термина к найденным, не вытесняя их.
/// </summary>
public sealed class LegalTermAlias
{
    public int Id { get; set; }

    public int LegalTermId { get; set; }
    public LegalTerm LegalTerm { get; set; } = null!;

    /// <summary>Слово или выражение, как его пишут: «Hartz IV», «Kaution», «вид на жительство».</summary>
    public required string Text { get; set; }

    /// <summary>Код языка из <see cref="Localization.SupportedLanguages"/>.</summary>
    public required string LanguageCode { get; set; }

    public AliasKind Kind { get; set; }

    /// <summary>Пояснение для модели и посетителя (по-немецки): «bis 2026; im geltenden SGB II: Grundsicherungsgeld».</summary>
    public string? Note { get; set; }

    /// <summary>Запись проверена человеком. Записи, составленные Claude Code, — не проверены.</summary>
    public bool IsReviewed { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Норма, к которой ведёт термин словаря (норма-якорь). Порядок — по важности.</summary>
public sealed class LegalTermNorm
{
    public int LegalTermId { get; set; }
    public LegalTerm LegalTerm { get; set; } = null!;

    public int NormId { get; set; }
    public Norm Norm { get; set; } = null!;

    public int Order { get; set; }
}
