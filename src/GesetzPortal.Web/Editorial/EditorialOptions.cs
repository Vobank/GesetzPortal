using System.Net;
using GesetzPortal.Infrastructure.Editorial;
using GesetzPortal.Infrastructure.Reading;
using Microsoft.AspNetCore.Antiforgery;

namespace GesetzPortal.Web.Editorial;

/// <summary>
/// Редакционная проверка и сообщения об ошибках для владельца (D46): страницы <c>/{язык}/redaktion…</c>. Только локально:
/// настройка включена при разработке, на запущенном сайте выключена (appsettings.Production.json), и даже при включённой —
/// только запросы с этого компьютера (loopback). Записывают файлы репозитория, поэтому на сервере не работают.
/// </summary>
public sealed class EditorialOptions
{
    public const string Section = "Editorial";

    /// <summary>По умолчанию выключено; включено только в appsettings.Development.json (проверка безопасности 08.11.2026).</summary>
    public bool Enabled { get; set; }

    /// <summary>Папка репозитория; пусто — ищется вверх от папки сайта (GesetzPortal.slnx). Для проверок — временная папка.</summary>
    public string? RepositoryPath { get; set; }
}

/// <summary>Файлы редакции в репозитории; Store = null — репозиторий не найден (сервер).</summary>
public sealed record EditorialRepository(EditorialStore? Store)
{
    /// <summary>
    /// Реестр проверок для пометки «проверено редакцией» на страницах сайта: локально — файл репозитория (отметка видна сразу
    /// после кнопки «Проверено»), на сервере — реестр, встроенный при сборке.
    /// </summary>
    public EditorialReviews Reviews() =>
        (Store?.Reviews() ?? EditorialReviews.Load()) is var reviews && FlaggedTexts?.Invoke() is { Count: > 0 } flagged
            ? reviews.Without(flagged) : reviews;

    /// <summary>Тексты с цифрой «проверить» (D69, <see cref="FigureFlags"/>): у них пометка «проверено редакцией» не показывается.</summary>
    public Func<IReadOnlySet<(string Kind, string Id)>>? FlaggedTexts { get; init; }
}

public static class EditorialAccess
{
    /// <summary>Можно ли открыть страницы редакции: настройка включена, файлы репозитория есть, запрос с этого компьютера.</summary>
    public static bool Allowed(HttpContext? context, EditorialOptions options, EditorialRepository repository) =>
        options.Enabled && repository.Store is not null
        && context is not null && GesetzPortal.Web.Consultation.SecurityHeaders.ConnectionAddress(context) is { } ip && IPAddress.IsLoopback(ip);

    public static DateOnly TodayBerlin() =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin")).DateTime);

    public static string TextUrl(string lang, string kind, string id, string textLang) =>
        $"/{lang}/redaktion/text?art={Uri.EscapeDataString(kind)}&id={Uri.EscapeDataString(id)}&sprache={textLang}";

    /// <summary>Формы страниц редакции: «Проверено», «Замечание», «Разобрано». Защита — только локально и токен формы.</summary>
    public static void Map(WebApplication app)
    {
        app.MapPost("/{lang}/redaktion/pruefen", async (string lang, HttpContext context, EditorialOptions options,
            EditorialRepository repository, IAntiforgery antiforgery) =>
        {
            if (await Rejected(context, options, repository, antiforgery) is { } rejected) return rejected;
            var form = await context.Request.ReadFormAsync();
            var (kind, id, textLang) = (form["art"].ToString(), form["id"].ToString(), form["sprache"].ToString());
            if (EditorialTexts.Find(kind, id, textLang) is not { } text) return Results.NotFound();
            repository.Store!.MarkReviewed(text, TodayBerlin());
            return Results.Redirect(TextUrl(lang, kind, id, textLang) + "&ok=geprueft");
        }).DisableAntiforgery();

        app.MapPost("/{lang}/redaktion/bemerkung", async (string lang, HttpContext context, EditorialOptions options,
            EditorialRepository repository, IAntiforgery antiforgery) =>
        {
            if (await Rejected(context, options, repository, antiforgery) is { } rejected) return rejected;
            var form = await context.Request.ReadFormAsync();
            var (kind, id, textLang, remark) = (form["art"].ToString(), form["id"].ToString(), form["sprache"].ToString(), form["text"].ToString());
            if (EditorialTexts.Find(kind, id, textLang) is not { } text) return Results.NotFound();
            if (remark.Trim().Length == 0) return Results.Redirect(TextUrl(lang, kind, id, textLang));
            repository.Store!.AddRemark(text, remark.Length > 4000 ? remark[..4000] : remark, TodayBerlin());
            return Results.Redirect(TextUrl(lang, kind, id, textLang) + "&ok=bemerkung");
        }).DisableAntiforgery();

        app.MapPost("/{lang}/redaktion/fehler-erledigt", async (string lang, HttpContext context, EditorialOptions options,
            EditorialRepository repository, IAntiforgery antiforgery, ErrorReportStore reports) =>
        {
            if (await Rejected(context, options, repository, antiforgery) is { } rejected) return rejected;
            var form = await context.Request.ReadFormAsync();
            if (!long.TryParse(form["id"], out var id)) return Results.BadRequest();
            await reports.SetResolvedAsync(id, form["erledigt"] == "1", context.RequestAborted);
            var back = form["zurueck"].ToString();
            return Results.Redirect(back.StartsWith($"/{lang}/redaktion/fehler", StringComparison.Ordinal) ? back : $"/{lang}/redaktion/fehler");
        }).DisableAntiforgery();
    }

    // «Не нашли? Отправить вопрос» (Q26): удаление по строке или по коду человека (Art. 17 DSGVO)
    public static void MapMissedQueries(WebApplication app) =>
        app.MapPost("/{lang}/redaktion/frage-loeschen", async (string lang, HttpContext context, EditorialOptions options,
            EditorialRepository repository, IAntiforgery antiforgery, MissedQueryStore store) =>
        {
            if (await Rejected(context, options, repository, antiforgery) is { } rejected) return rejected;
            var form = await context.Request.ReadFormAsync();
            var deleted = long.TryParse(form["id"], out var id)
                ? await store.DeleteAsync(id, context.RequestAborted) > 0
                : await store.DeleteByCodeAsync(form["code"].ToString(), context.RequestAborted);
            return Results.Redirect($"/{lang}/redaktion/fragen?ok={(deleted ? "geloescht" : "unbekannt")}");
        }).DisableAntiforgery();

    private static async Task<IResult?> Rejected(HttpContext context, EditorialOptions options, EditorialRepository repository, IAntiforgery antiforgery)
    {
        if (!Allowed(context, options, repository)) return Results.NotFound();
        try { await antiforgery.ValidateRequestAsync(context); }
        catch (AntiforgeryValidationException) { return Results.BadRequest(); }
        return null;
    }
}
