using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;

namespace GesetzPortal.Web.Consultation;

/// <summary>
/// Заголовки безопасности и защита от ботов (задание владельца 04.11.2026, ночь; D30). Сайт — только свои скрипты, стили,
/// шрифты и картинки: строгая CSP без 'unsafe-inline'; встраивание в чужие страницы запрещено.
/// </summary>
public static class SecurityHeaders
{
    /// <summary>
    /// CSP: всё только с этого сайта; картинки — ещё data: (иконки SVG в CSS); формы — только на этот сайт; без плагинов.
    /// connect-src 'self' — Blazor (на будущее, если появятся интерактивные части).
    /// </summary>
    public const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; font-src 'self'; connect-src 'self'; " +
        "object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    public static void Use(WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            var h = context.Response.Headers;
            // upgrade-insecure-requests — только когда страница уже пришла по https (за Caddy: X-Forwarded-Proto)
            h["Content-Security-Policy"] = context.Request.IsHttps ? ContentSecurityPolicy + "; upgrade-insecure-requests" : ContentSecurityPolicy;
            h["X-Content-Type-Options"] = "nosniff";
            h["X-Frame-Options"] = "DENY";
            h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=(), usb=(), interest-cohort=()";
            h["Cross-Origin-Opener-Policy"] = "same-origin";
            h["Cross-Origin-Resource-Policy"] = "same-origin";
            await next();
        });
    }

    /// <summary>Адрес посетителя за прокси (Caddy на том же сервере): X-Forwarded-For только от localhost.</summary>
    public static void UseForwardedHeaders(WebApplication app) =>
        app.UseForwardedHeaders(new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto });

    /// <summary>Сколько поисков за минуту с одного адреса (форма и открытие результатов вместе).</summary>
    public const int SearchPerMinute = 30;

    /// <summary>Сколько сообщений об ошибке за 10 минут с одного адреса.</summary>
    public const int ErrorReportsPer10Minutes = 5;

    /// <summary>
    /// Ограничение частоты (защита от ботов): поиск — <see cref="SearchPerMinute"/> в минуту, «Сообщить об ошибке» —
    /// <see cref="ErrorReportsPer10Minutes"/> за 10 минут с одного IP-адреса. Адрес — только ключ счётчика в памяти, на время
    /// окна; не пишется ни в базу, ни в журнал. Остальные страницы не ограничиваются.
    /// </summary>
    public static void AddRateLimits(IServiceCollection services) => services.AddRateLimiter(options =>
    {
        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        {
            var kind = Kind(context.Request.Path.Value ?? "", context.Request.Method);
            if (kind is null) return RateLimitPartition.GetNoLimiter("");
            var key = kind + ":" + (context.Connection.RemoteIpAddress?.ToString() ?? "-");
            return kind == "fehler"
                ? RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
                    { PermitLimit = ErrorReportsPer10Minutes, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 })
                : RateLimitPartition.GetSlidingWindowLimiter(key, _ => new SlidingWindowRateLimiterOptions
                    { PermitLimit = SearchPerMinute, Window = TimeSpan.FromMinutes(1), SegmentsPerWindow = 6, QueueLimit = 0 });
        });
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.OnRejected = async (context, ct) =>
        {
            var response = context.HttpContext.Response;
            // Страница «не найдено» для 429 не подходит — короткий ответ на двух языках
            if (context.HttpContext.Features.Get<IStatusCodePagesFeature>() is { } pages) pages.Enabled = false;
            response.Headers.RetryAfter = "60";
            response.ContentType = "text/html; charset=utf-8";
            await response.WriteAsync(
                "<!DOCTYPE html><html lang=\"de\"><meta charset=\"utf-8\"><title>GesetzPortal</title>" +
                "<p>Zu viele Anfragen. Bitte warten Sie eine Minute.</p><p lang=\"ru\">Слишком много запросов. Подождите минуту.</p></html>", ct);
        };
    });

    /// <summary>Что ограничивать: поиск (POST /{язык}/suchen и GET /{язык}/suche…) и отправку сообщения об ошибке.</summary>
    public static string? Kind(string path, string method)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length < 2) return null;
        return segments[1] switch
        {
            "suchen" when HttpMethods.IsPost(method) => "suche",
            "suche" when HttpMethods.IsGet(method) && segments.Length <= 3 => "suche",
            "fehler-senden" when HttpMethods.IsPost(method) => "fehler",
            _ => null,
        };
    }
}
