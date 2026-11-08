using GesetzPortal.Core.Feedback;
using GesetzPortal.Core.Localization;
using GesetzPortal.Infrastructure.Reading;
using Microsoft.AspNetCore.Antiforgery;

namespace GesetzPortal.Web.Consultation;

/// <summary>
/// «Не нашли? Отправить вопрос» (Q26, «да» владельца 08.11.2026): по умолчанию выключено; включено только у себя
/// (appsettings.Development.json), на сервере — после юриста (E2: текст согласия, Art. 9, код удаления).
/// </summary>
public sealed class MissedQueryOptions
{
    public const string Section = "MissedQueries";

    /// <summary>По умолчанию выключено; включено только в appsettings.Development.json.</summary>
    public bool Enabled { get; set; }
}

/// <summary>Не больше <see cref="MaxPerWindow"/> отправленных вопросов за <see cref="Window"/> на весь сайт (без IP).</summary>
public sealed class MissedQueryLimiter(TimeProvider time)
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
            while (_recent.Count > 0 && now - _recent.Peek() >= Window) _recent.Dequeue();
            if (_recent.Count >= MaxPerWindow) return false;
            _recent.Enqueue(now);
            return true;
        }
    }
}

/// <summary>
/// Приём формы: POST <c>/{язык}/frage-senden/absenden</c> — защита от подделки, галочка согласия обязательна, вопрос не пустой;
/// нормы, которые показал поиск, — из памяти по номеру поиска (D24), не из формы. После — страница с кодом удаления.
/// </summary>
public static class MissedQueries
{
    public static string FormUrl(string lang, string? searchId, MissedQueryKind kind) =>
        $"/{lang}/frage-senden?art={(kind == MissedQueryKind.NothingFound ? "nichts" : "unpassend")}" +
        (searchId is null ? "" : "&suche=" + Uri.EscapeDataString(searchId));

    public static void Map(WebApplication app)
    {
        app.MapPost("/{lang}/frage-senden/absenden", async (string lang, HttpContext context, MissedQueryOptions options, MissedQueryStore store,
            MissedQueryLimiter limiter, SearchQueryStore searches, IAntiforgery antiforgery) =>
        {
            if (!options.Enabled || !SupportedLanguages.IsSupported(lang)) return Results.NotFound();
            try { await antiforgery.ValidateRequestAsync(context); }
            catch (AntiforgeryValidationException) { return Results.BadRequest(); }
            var form = await context.Request.ReadFormAsync();
            var text = form["text"].ToString().Trim();
            var kind = form["art"] == "nichts" ? MissedQueryKind.NothingFound : MissedQueryKind.NotFitting;
            var searchId = form["suche"].ToString();
            var back = FormUrl(lang, searchId.Length is > 0 and <= 32 ? searchId : null, kind);
            if (text.Length == 0) return Results.Redirect(back + "&fehler=leer");
            if (form["zustimmung"] != "1") return Results.Redirect(back + "&fehler=zustimmung");
            if (!limiter.TryAcquire()) return Results.Redirect(back + "&fehler=zuviel");
            var code = await store.AddAsync(text, lang, kind, searches.Shown(searchId), context.RequestAborted);
            context.Response.Headers.Location = $"/{lang}/frage-senden?gesendet={code}";
            return Results.StatusCode(StatusCodes.Status303SeeOther);
        }).DisableAntiforgery();
    }
}
