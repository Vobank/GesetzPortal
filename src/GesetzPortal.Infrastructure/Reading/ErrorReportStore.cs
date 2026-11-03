using GesetzPortal.Core.Feedback;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Infrastructure.Persistence.Configurations;

namespace GesetzPortal.Infrastructure.Reading;

/// <summary>Сохранение сообщений «Сообщить об ошибке» (D27): язык, путь страницы, текст — без IP, имени и e-mail.</summary>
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
}
