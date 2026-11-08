using GesetzPortal.Core.Localization;
using GesetzPortal.Infrastructure.Reading;

namespace GesetzPortal.Web.Consultation;

/// <summary>
/// «Сообщить об ошибке» (решение владельца 03.11.2026): ссылка на странице нормы, темы и под ответом ведёт на
/// <c>/{язык}/fehler?seite=…</c>; форма отправляет POST на <c>/{язык}/fehler-senden</c>. Сохраняются только адрес страницы
/// (без параметров) и текст человека — без IP, имени и e-mail. От потока сообщений — общий предел на весь сайт
/// (<see cref="ErrorReportLimiter"/>), без учёта адресов.
/// </summary>
public static class ErrorReports
{
    /// <summary>Ссылка «Сообщить об ошибке» для страницы: только путь, без параметров (вопрос из адреса не попадает).</summary>
    public static string LinkFor(string lang, string pagePath) =>
        $"/{lang}/fehler?seite={Uri.EscapeDataString(PathOnly(pagePath))}";

    /// <summary>Путь страницы своего сайта без параметров и якоря; иначе пусто.</summary>
    public static string PathOnly(string? path)
    {
        if (string.IsNullOrEmpty(path) || !path.StartsWith('/') || path.StartsWith("//") || path.StartsWith("/\\")) return "";
        var cut = path.IndexOfAny(['?', '#']);
        var result = cut >= 0 ? path[..cut] : path;
        if (result.Any(char.IsControl)) return "";
        return result.Length > 300 ? result[..300] : result;
    }

    public static void Map(WebApplication app)
    {
        app.MapPost("/{lang}/fehler-senden", async (string lang, HttpContext context, ErrorReportStore reports,
            ErrorReportLimiter limiter) =>
        {
            if (!SupportedLanguages.IsSupported(lang)) return Results.NotFound();
            // Форму нельзя отправить с чужой страницы (проверка безопасности 08.11.2026): иначе чужой сайт заполнял бы базу
            // сообщениями от браузеров своих посетителей и исчерпывал общий предел
            try
            {
                await context.RequestServices.GetRequiredService<Microsoft.AspNetCore.Antiforgery.IAntiforgery>().ValidateRequestAsync(context);
            }
            catch (Microsoft.AspNetCore.Antiforgery.AntiforgeryValidationException)
            {
                return Results.BadRequest();
            }
            var form = await context.Request.ReadFormAsync();
            var page = PathOnly(form["seite"].ToString());
            var text = form["text"].ToString().Trim();
            var back = $"/{lang}/fehler?seite={Uri.EscapeDataString(page)}";
            if (text.Length == 0) return Results.Redirect(back);
            if (!limiter.TryAcquire()) return Results.Redirect(back + "&zuviel=1");
            await reports.AddAsync(lang, page, text, context.RequestAborted);
            return Results.Redirect(back + "&gesendet=1");
        }).DisableAntiforgery();
    }
}

/// <summary>Не больше <see cref="MaxPerWindow"/> сообщений об ошибке за <see cref="Window"/> на весь сайт (без IP).</summary>
public sealed class ErrorReportLimiter(TimeProvider time)
{
    public const int MaxPerWindow = 30;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(10);

    private readonly Queue<DateTimeOffset> _recent = new();
    private readonly Lock _lock = new();

    public bool TryAcquire()
    {
        var now = time.GetUtcNow();
        lock (_lock)
        {
            while (_recent.Count > 0 && now - _recent.Peek() > Window) _recent.Dequeue();
            if (_recent.Count >= MaxPerWindow) return false;
            _recent.Enqueue(now);
            return true;
        }
    }
}
