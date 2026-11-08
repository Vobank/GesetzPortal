using GesetzPortal.Infrastructure.Cases;
using GesetzPortal.Web.Cases;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;

namespace GesetzPortal.Tests.Web;

/// <summary>Ответ того, кто не вошёл, до входа (замечание владельца 09.11.2026, п. 3): только своим браузером и один раз.</summary>
public class PendingAnswersTests
{
    private static readonly NewCaseEntry Answer = new("Вопрос", "Answered", "Ответ", "[]", "[]", "test", Charged: false);

    private static PendingAnswers Store() => new(new MemoryCache(new MemoryCacheOptions { SizeLimit = 10 }));

    private static HttpContext WithCookie(string? value)
    {
        var context = new DefaultHttpContext();
        if (value is not null) context.Request.Headers.Cookie = $"{PendingAnswers.Cookie}={value}";
        return context;
    }

    [Fact]
    public void Answer_is_taken_once_by_the_same_browser()
    {
        var store = Store();
        var id = PendingAnswers.NewId();
        store.Put(id, "ru", Answer);

        var taken = store.Take(WithCookie(id), id);
        Assert.NotNull(taken);
        Assert.Equal("ru", taken.Value.Language);
        Assert.Equal("Ответ", taken.Value.Answer.AnswerText);

        Assert.Null(store.Take(WithCookie(id), id));
    }

    [Fact]
    public void Another_browser_cannot_take_the_answer()
    {
        var store = Store();
        var id = PendingAnswers.NewId();
        store.Put(id, "ru", Answer);

        Assert.Null(store.Take(WithCookie(null), id));
        Assert.Null(store.Take(WithCookie(PendingAnswers.NewId()), id));
        // Чужие попытки ответ не забирают — свой браузер его получает
        Assert.NotNull(store.Take(WithCookie(id), id));
    }

    [Fact]
    public void Cookie_lives_one_hour_and_is_http_only()
    {
        var context = new DefaultHttpContext();
        PendingAnswers.Remember(context, "abc");
        var header = context.Response.Headers.SetCookie.ToString().ToLowerInvariant();
        Assert.Contains("gp_antwort=abc", header);
        Assert.Contains("max-age=3600", header);
        Assert.Contains("httponly", header);
        Assert.Contains("samesite=lax", header);
    }

    [Fact]
    public void Ids_are_random_and_url_safe()
    {
        var ids = Enumerable.Range(0, 100).Select(_ => PendingAnswers.NewId()).ToList();
        Assert.Equal(100, ids.Distinct().Count());
        Assert.All(ids, id => Assert.Matches("^[A-Za-z0-9_-]{12}$", id));
    }
}
