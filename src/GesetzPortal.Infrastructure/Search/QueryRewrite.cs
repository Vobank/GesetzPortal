namespace GesetzPortal.Infrastructure.Search;

/// <summary>
/// Переписывание вопроса перед поиском (решение S8, Q15): языковая модель исправляет опечатки и называет
/// немецкие юридические слова («хозяин хочет меня выселить» → «Kündigung Eigenbedarf Vermieter Wohnung»).
/// Поиск идёт по исходному и по переписанному вопросу, списки объединяются. Реализация — в проекте Ai
/// (модель меняется настройкой); при любом сбое возвращается null — поиск идёт только по исходному вопросу.
/// </summary>
public interface IQueryRewriter
{
    /// <summary>Немецкий поисковый запрос или null (выключено, сбой, пустой ответ).</summary>
    Task<string?> RewriteAsync(string query, CancellationToken ct);
}
