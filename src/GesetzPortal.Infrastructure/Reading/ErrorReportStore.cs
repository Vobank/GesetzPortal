using GesetzPortal.Core.Feedback;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Infrastructure.Reading;

/// <summary>Страница со счётчиком сообщений: адрес и сколько всего / не разобрано.</summary>
public sealed record ErrorReportPageCount(string PagePath, int Total, int Open);

public sealed class ErrorReportStore(GesetzPortalDbContext db, TimeProvider time)
{
    public async Task AddAsync(string languageCode, string pagePath, string text, CancellationToken ct)
    {
        db.ErrorReports.Add(new ErrorReport
        {
            LanguageCode = languageCode,
            PagePath = pagePath.Length > ErrorReportConfiguration.MaxPathLength ? pagePath[..ErrorReportConfiguration.MaxPathLength] : pagePath,
            Text = text.Length > ErrorReportConfiguration.MaxTextLength ? text[..ErrorReportConfiguration.MaxTextLength] : text,
            CreatedAt = time.GetUtcNow(),
        });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Сообщения для страницы владельца (D46): по странице и состоянию, новые сверху.</summary>
    /// <param name="open">true — не разобранные, false — разобранные, null — все.</param>
    public async Task<IReadOnlyList<ErrorReport>> ListAsync(string? pagePath, bool? open, int limit, CancellationToken ct)
    {
        var query = db.ErrorReports.AsNoTracking();
        if (!string.IsNullOrEmpty(pagePath)) query = query.Where(r => r.PagePath == pagePath);
        if (open is true) query = query.Where(r => r.ResolvedAt == null);
        if (open is false) query = query.Where(r => r.ResolvedAt != null);
        return await query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).Take(limit).ToListAsync(ct);
    }

    /// <summary>Страницы, о которых сообщали: для фильтра (сначала с неразобранными).</summary>
    public async Task<IReadOnlyList<ErrorReportPageCount>> PagesAsync(CancellationToken ct) =>
        (await db.ErrorReports.AsNoTracking()
            .GroupBy(r => r.PagePath)
            .Select(g => new ErrorReportPageCount(g.Key, g.Count(), g.Count(r => r.ResolvedAt == null)))
            .ToListAsync(ct))
        .OrderByDescending(p => p.Open).ThenBy(p => p.PagePath, StringComparer.Ordinal).ToList();

    /// <summary>Отметить «разобрано» (или снять отметку).</summary>
    public async Task<bool> SetResolvedAsync(long id, bool resolved, CancellationToken ct) =>
        await db.ErrorReports.Where(r => r.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ResolvedAt, resolved ? time.GetUtcNow() : null), ct) > 0;
}
