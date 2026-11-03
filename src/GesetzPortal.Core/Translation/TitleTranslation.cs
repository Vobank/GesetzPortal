namespace GesetzPortal.Core.Translation;

/// <summary>
/// Перевод немецкого заголовка (нормы или закона) на язык интерфейса — автоматический (решение владельца 03.11.2026, Q22).
/// Один перевод на одинаковый немецкий текст: «Inkrafttreten» переводится один раз для всех законов. Текст норм не
/// переводится. На сайте показывается под немецким заголовком с пометкой «перевод автоматический».
/// </summary>
public sealed class TitleTranslation
{
    public long Id { get; set; }

    /// <summary>Код языка интерфейса: "ru".</summary>
    public required string LanguageCode { get; set; }

    /// <summary>SHA-256 нормализованного немецкого текста (шестнадцатеричный) — ключ поиска перевода.</summary>
    public required string SourceHash { get; set; }

    /// <summary>Немецкий текст, который переводился (для проверки и повторного перевода).</summary>
    public required string SourceText { get; set; }

    public required string Text { get; set; }

    /// <summary>Чем переведено: "anthropic:claude-haiku-5-5".</summary>
    public required string Model { get; set; }

    /// <summary>Когда переведено (UTC).</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Перевод проверен человеком; пока все — автоматические (false).</summary>
    public bool IsReviewed { get; set; }
}
