using System.Security.Cryptography;
using GesetzPortal.Infrastructure.Cases;
using Microsoft.Extensions.Caching.Memory;

namespace GesetzPortal.Web.Cases;

/// <summary>
/// Ответ человека, который не вошёл (замечание владельца 09.11.2026, п. 3): «Задать уточняющий вопрос» → «Войти» → тот же
/// ответ, уже сохранённый делом. До входа ответ держится только в памяти сервера, не дольше <see cref="Lifetime"/>, без
/// базы и журналов (как поиск по короткой ссылке, D24). Номер связан с браузером cookie <see cref="Cookie"/>: чужую ссылку
/// «сохранить ответ» в своё дело не подсунуть.
/// </summary>
public sealed class PendingAnswers(IMemoryCache cache)
{
    public const string Cookie = "gp_antwort";
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);

    private sealed record Entry(string Language, NewCaseEntry Answer);

    /// <summary>Новый номер (72 случайных бита) — ставится до потокового вывода страницы, вместе с cookie.</summary>
    public static string NewId() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(9)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static void Remember(HttpContext context, string id) =>
        context.Response.Cookies.Append(Cookie, id, new CookieOptions
        {
            HttpOnly = true,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            IsEssential = true,
            Path = "/",
            MaxAge = Lifetime,
        });

    public void Put(string id, string language, NewCaseEntry answer) =>
        cache.Set(Key(id), new Entry(language, answer), new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = Lifetime, Size = 1 });

    /// <summary>Забрать ответ (один раз): номер из адреса должен совпасть с cookie этого браузера.</summary>
    public (string Language, NewCaseEntry Answer)? Take(HttpContext context, string id)
    {
        if (id.Length is 0 or > 32 || context.Request.Cookies[Cookie] != id) return null;
        if (!cache.TryGetValue(Key(id), out Entry? entry) || entry is null) return null;
        cache.Remove(Key(id));
        context.Response.Cookies.Delete(Cookie, new CookieOptions { Path = "/" });
        return (entry.Language, entry.Answer);
    }

    private static string Key(string id) => "antwort:" + id;
}
