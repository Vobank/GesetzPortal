namespace GesetzPortal.Core.Feedback;

/// <summary>
/// Сообщение об ошибке на странице (решение владельца 03.11.2026): только адрес страницы и текст, который человек
/// написал сам. Ни имени, ни e-mail, ни IP-адреса не сохраняется. Хранится до разбора, не дольше полугода
/// (импортёр удаляет старые).
/// </summary>
public sealed class ErrorReport
{
    public long Id { get; set; }

    /// <summary>Язык страницы: "ru".</summary>
    public required string LanguageCode { get; set; }

    /// <summary>Адрес страницы без параметров: "/ru/gesetze/bgb/573".</summary>
    public required string PagePath { get; set; }

    /// <summary>Текст сообщения (до 2 000 знаков).</summary>
    public required string Text { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Когда владелец отметил сообщение «разобрано» (страница сообщений, D46); null — не разобрано.</summary>
    public DateTimeOffset? ResolvedAt { get; set; }
}
