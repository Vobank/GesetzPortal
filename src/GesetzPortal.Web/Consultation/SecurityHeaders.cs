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

    /// <summary>
    /// Адрес посетителя за прокси: X-Forwarded-For принимается только от localhost и из частных сетей (Caddy в сети Docker,
    /// D39). Раньше — только localhost: за Caddy в Docker все посетители получали адрес Caddy и делили один счётчик
    /// ограничения поиска (найдено проверкой рабочего режима 04.11.2026). Сайт наружу не открыт (только через Caddy),
    /// поэтому подставить чужой адрес извне нельзя.
    /// </summary>
    public static void UseForwardedHeaders(WebApplication app)
    {
        // Адрес самого соединения — до замены на X-Forwarded-For: по нему пускают в редакцию (только этот компьютер).
        // Иначе любой узел частной сети прислал бы «X-Forwarded-For: 127.0.0.1» (проверка безопасности 08.11.2026)
        app.Use(async (context, next) =>
        {
            context.Items[ConnectionAddressKey] = context.Connection.RemoteIpAddress;
            await next();
        });
        app.UseForwardedHeaders(ForwardedOptions());
    }

    private const string ConnectionAddressKey = "gp-connection-address";

    /// <summary>Адрес, с которого пришло соединение (без учёта X-Forwarded-For).</summary>
    public static System.Net.IPAddress? ConnectionAddress(HttpContext context) =>
        context.Items.TryGetValue(ConnectionAddressKey, out var value) ? value as System.Net.IPAddress : context.Connection.RemoteIpAddress;

    public static ForwardedHeadersOptions ForwardedOptions()
    {
        var options = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto };
        foreach (var network in PrivateNetworks) options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
        return options;
    }

    /// <summary>Частные сети IPv4/IPv6 (RFC 1918, RFC 4193) — внутренние сети Docker.</summary>
    public static readonly IReadOnlyList<string> PrivateNetworks = ["10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "fc00::/7"];

    /// <summary>Сколько поисков за минуту с одного адреса (форма и открытие результатов вместе).</summary>
    public const int SearchPerMinute = 30;

    /// <summary>Сколько сообщений об ошибке за 10 минут с одного адреса.</summary>
    public const int ErrorReportsPer10Minutes = 5;

    /// <summary>
    /// Ограничение частоты (защита от ботов): поиск — <see cref="SearchPerMinute"/> в минуту, «Сообщить об ошибке» —
    /// <see cref="ErrorReportsPer10Minutes"/> за 10 минут с одного IP-адреса. Адрес — только ключ счётчика в памяти, на время
    /// окна; не пишется ни в базу, ни в журнал. Остальные страницы не ограничиваются.
    /// </summary>
    public static void AddRateLimits(IServiceCollection services, GesetzPortal.Web.Accounts.AccountOptions accounts) => services.AddRateLimiter(options =>
    {
        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        {
            var kind = Kind(context.Request.Path.Value ?? "", context.Request.Method);
            if (kind is null) return RateLimitPartition.GetNoLimiter("");
            var key = kind + ":" + ClientKey(context.Connection.RemoteIpAddress);
            // Вход, регистрация, сброс пароля (D73): сразу — несколько попыток, дальше — одна в 30 секунд (до 120 в час)
            if (kind == "konto")
                return RateLimitPartition.GetTokenBucketLimiter(key, _ => new TokenBucketRateLimiterOptions
                {
                    TokenLimit = accounts.AttemptsBurst, TokensPerPeriod = 1, ReplenishmentPeriod = TimeSpan.FromSeconds(30),
                    QueueLimit = 0, AutoReplenishment = true,
                });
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
            // Формы аккаунта — обратно на ту же страницу с понятным сообщением «слишком много попыток»
            var request = context.HttpContext.Request;
            if (Kind(request.Path.Value ?? "", request.Method) == "konto")
            {
                response.StatusCode = StatusCodes.Status303SeeOther;
                response.Headers.Location = (request.Path.Value ?? "/") + "?fehler=zuoft";
                return;
            }
            response.Headers.RetryAfter = "60";
            response.ContentType = "text/html; charset=utf-8";
            await response.WriteAsync(
                "<!DOCTYPE html><html lang=\"de\"><meta charset=\"utf-8\"><title>GesetzPortal</title>" +
                "<p>Zu viele Anfragen. Bitte warten Sie eine Minute.</p><p lang=\"ru\">Слишком много запросов. Подождите минуту.</p></html>", ct);
        };
    });

    /// <summary>
    /// Ключ посетителя для ограничений частоты: IPv4 — адрес, IPv6 — сеть /64 (у одного подключения обычно целая /64, адрес в
    /// ней можно менять на каждый запрос; проверка безопасности 08.11.2026). Только ключ счётчика в памяти, нигде не пишется.
    /// </summary>
    public static string ClientKey(System.Net.IPAddress? address)
    {
        if (address is null) return "-";
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetworkV6) return address.ToString();
        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return new System.Net.IPAddress(bytes) + "/64";
    }

    /// <summary>Формы входа и регистрации (D73): POST на эти страницы ограничивается.</summary>
    public static readonly IReadOnlySet<string> AccountForms = new HashSet<string>
    {
        "anmelden", "registrieren", "bestaetigen", "bestaetigung-senden", "passwort-vergessen", "passwort-neu", "zwei-faktor",
        "sicherheit", "email", "email-bestaetigen", "email-zuruecknehmen", "daten", "zwei-faktor-einrichten",
    };

    /// <summary>Что ограничивать: поиск (POST /{язык}/suchen и GET /{язык}/suche…) и отправку сообщения об ошибке.</summary>
    public static string? Kind(string path, string method)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length < 2) return null;
        return segments[1].ToLowerInvariant() switch
        {
            "suchen" when HttpMethods.IsPost(method) => "suche",
            "suche" when HttpMethods.IsGet(method) && segments.Length <= 3 => "suche",
            "fehler-senden" or "frage-senden" when HttpMethods.IsPost(method) => "fehler",
            "konto-aktion" when HttpMethods.IsPost(method) => "konto",
            "konto" when HttpMethods.IsPost(method) && segments.Length >= 3 && AccountForms.Contains(segments[2].ToLowerInvariant()) => "konto",
            _ => null,
        };
    }
}
