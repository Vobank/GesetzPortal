using System.Security.Cryptography;
using Microsoft.Extensions.Caching.Memory;

namespace GesetzPortal.Web.Consultation;

/// <summary>
/// Вопросы поиска по короткой ссылке (решение владельца 03.11.2026, D24): вопрос отправляется формой (POST) и не стоит в
/// адресе страницы — сайт кладёт его сюда под случайным номером и открывает <c>/{язык}/suche/{номер}</c>. Так работают
/// «назад» и повторное открытие, а вопрос не попадает ни в адрес, ни в историю браузера, ни в журналы сервера.
/// Хранится только в памяти сервера и недолго (<see cref="Lifetime"/>, при каждом открытии срок продлевается, но не дольше
/// <see cref="MaxLifetime"/>); после перезапуска ссылки устаревают. Ни в базу, ни в журнал вопрос не пишется.
/// </summary>
public sealed class SearchQueryStore(IMemoryCache cache)
{
    /// <summary>Сколько живёт ссылка без открытия.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);

    /// <summary>Сколько живёт ссылка в любом случае.</summary>
    public static readonly TimeSpan MaxLifetime = TimeSpan.FromHours(6);

    public const int MaxLength = 500;

    /// <summary>Положить вопрос, вернуть номер для адреса (12 знаков, 72 случайных бита).</summary>
    public string Add(string question, bool precise = false)
    {
        var text = question.Trim();
        if (text.Length > MaxLength) text = text[..MaxLength];
        var id = Base64Url(RandomNumberGenerator.GetBytes(9));
        cache.Set(Key(id), new Entry(text, precise), new MemoryCacheEntryOptions
        {
            SlidingExpiration = Lifetime,
            AbsoluteExpirationRelativeToNow = MaxLifetime,
            Size = 1,
        });
        return id;
    }

    /// <summary>Вопрос по номеру; false — ссылка устарела или неверна.</summary>
    public bool TryGet(string? id, out string question) => TryGet(id, out question, out _);

    /// <summary>Вопрос и пометка «Искать точнее» (переписать моделью, P9).</summary>
    public bool TryGet(string? id, out string question, out bool precise)
    {
        question = "";
        precise = false;
        if (string.IsNullOrEmpty(id) || id.Length > 32) return false;
        if (cache.TryGetValue(Key(id), out Entry? entry) && entry is not null) { question = entry.Text; precise = entry.Precise; return true; }
        return false;
    }

    /// <summary>
    /// Нормы, которые показал поиск по этой ссылке (для «Не нашли? Отправить вопрос», Q26): только номера норм, в памяти,
    /// столько же, сколько живёт ссылка.
    /// </summary>
    public void SetShown(string id, IEnumerable<string> citations) =>
        cache.Set("gezeigt:" + id, citations.Take(10).ToArray(), new MemoryCacheEntryOptions
        {
            SlidingExpiration = Lifetime,
            AbsoluteExpirationRelativeToNow = MaxLifetime,
            Size = 1,
        });

    public IReadOnlyList<string> Shown(string? id) =>
        id is { Length: > 0 and <= 32 } && cache.TryGetValue("gezeigt:" + id, out string[]? shown) && shown is not null ? shown : [];

    private sealed record Entry(string Text, bool Precise);

    private static string Key(string id) => "suche:" + id;

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
