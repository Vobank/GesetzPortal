using GesetzPortal.Core.Cases;
using GesetzPortal.Infrastructure.Packages;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Infrastructure.Cases;

/// <summary>Раздел дела для записи: вопрос и ответ консультации (нормы и ссылки — JSON от слоя сайта).</summary>
public sealed record NewCaseEntry(string Question, string Status, string AnswerText, string NormsJson, string CitationsJson, string Model, bool Charged);

/// <summary>Строка списка «Мои вопросы».</summary>
public sealed record CaseSummary(Guid Id, int Number, string Title, DateTimeOffset CreatedAt, DateTimeOffset LastActivityAt, int Entries);

/// <summary>
/// «Дела» (решение владельца 08.11.2026, Q28, вариант А): вопрос и уточнения. Все действия — только в своём аккаунте.
/// Срок хранения — <see cref="PackageOffer.CaseRetentionMonths"/> месяцев после последнего вопроса; удаление — сразу и
/// целиком (дело и все разделы), без восстановления.
/// </summary>
public sealed class CaseStore(GesetzPortalDbContext db, PackageOffer offer, TimeProvider time)
{
    /// <summary>Название дела — начало первого вопроса.</summary>
    public static string TitleOf(string question)
    {
        var t = string.Join(' ', question.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return t.Length <= 120 ? t : t[..117].TrimEnd() + "…";
    }

    /// <summary>Новое дело с первым вопросом; номер — следующий у этого человека.</summary>
    public async Task<ConsultationCase> CreateAsync(Guid accountId, string language, NewCaseEntry first, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        for (var attempt = 0; ; attempt++)
        {
            var number = (await db.ConsultationCases.Where(c => c.AccountId == accountId).MaxAsync(c => (int?)c.Number, ct) ?? 0) + 1;
            var item = new ConsultationCase
            {
                Id = Guid.NewGuid(), AccountId = accountId, Number = number, Title = TitleOf(first.Question),
                Language = language, CreatedAt = now, LastActivityAt = now,
                Entries = [Entry(first, 1, now)],
            };
            db.ConsultationCases.Add(item);
            try
            {
                await db.SaveChangesAsync(ct);
                return item;
            }
            catch (DbUpdateException) when (attempt < 3)
            {
                // Два вопроса одновременно получили один номер — следующий
                db.ChangeTracker.Clear();
            }
        }
    }

    /// <summary>Уточнение в деле; срок хранения считается заново.</summary>
    public async Task<CaseEntry> AddAsync(Guid accountId, Guid caseId, NewCaseEntry entry, CancellationToken ct)
    {
        var item = await db.ConsultationCases.FirstOrDefaultAsync(c => c.Id == caseId && c.AccountId == accountId, ct)
            ?? throw new InvalidOperationException("Дело не найдено.");
        var now = time.GetUtcNow();
        var position = (await db.CaseEntries.Where(e => e.CaseId == caseId).MaxAsync(e => (int?)e.Position, ct) ?? 0) + 1;
        var row = Entry(entry, position, now);
        row.CaseId = caseId;
        db.CaseEntries.Add(row);
        item.LastActivityAt = now;
        await db.SaveChangesAsync(ct);
        return row;
    }

    private static CaseEntry Entry(NewCaseEntry e, int position, DateTimeOffset now) => new()
    {
        Position = position, Question = e.Question, Status = e.Status, AnswerText = e.AnswerText, NormsJson = e.NormsJson,
        CitationsJson = e.CitationsJson, Model = e.Model, Charged = e.Charged, CreatedAt = now,
    };

    /// <summary>Дело со всеми разделами — только своё; истёкшее не показывается (удалит фоновая очистка).</summary>
    public async Task<ConsultationCase?> GetAsync(Guid accountId, Guid caseId, CancellationToken ct)
    {
        var item = await db.ConsultationCases.AsNoTracking().Include(c => c.Entries)
            .FirstOrDefaultAsync(c => c.Id == caseId && c.AccountId == accountId, ct);
        if (item is null || IsExpired(item)) return null;
        item.Entries = item.Entries.OrderBy(e => e.Position).ToList();
        return item;
    }

    public async Task<IReadOnlyList<CaseSummary>> ListAsync(Guid accountId, CancellationToken ct)
    {
        var from = ExpiryCutoff();
        return await db.ConsultationCases.AsNoTracking()
            .Where(c => c.AccountId == accountId && c.LastActivityAt >= from)
            .OrderByDescending(c => c.LastActivityAt)
            .Select(c => new CaseSummary(c.Id, c.Number, c.Title, c.CreatedAt, c.LastActivityAt, c.Entries.Count))
            .ToListAsync(ct);
    }

    /// <summary>До какого времени хранится дело.</summary>
    public DateTimeOffset KeptUntil(DateTimeOffset lastActivity) => lastActivity.AddMonths(offer.CaseRetentionMonths);

    private DateTimeOffset ExpiryCutoff() => time.GetUtcNow().AddMonths(-offer.CaseRetentionMonths);

    private bool IsExpired(ConsultationCase item) => item.LastActivityAt < ExpiryCutoff();

    /// <summary>
    /// Будет ли следующее уточнение бесплатным: первые <see cref="PackageOffer.FreeFollowUps"/> уточнений в деле —
    /// бесплатно (решение владельца 08.11.2026: «первое уточнение в деле — бесплатно, дальше каждое — 1 ответ из пакета»).
    /// </summary>
    public bool NextFollowUpIsFree(ConsultationCase item) => item.Entries.Count - 1 < offer.FreeFollowUps;

    /// <summary>Удалить дело сразу и целиком (без восстановления). false — не найдено.</summary>
    public async Task<bool> DeleteAsync(Guid accountId, Guid caseId, CancellationToken ct) =>
        await db.ConsultationCases.Where(c => c.Id == caseId && c.AccountId == accountId).ExecuteDeleteAsync(ct) > 0;

    /// <summary>Все дела человека (удаление аккаунта).</summary>
    public Task<int> DeleteAllAsync(Guid accountId, CancellationToken ct) =>
        db.ConsultationCases.Where(c => c.AccountId == accountId).ExecuteDeleteAsync(ct);

    /// <summary>Дела, где последний вопрос старше срока хранения (фоновая очистка раз в несколько часов).</summary>
    public Task<int> DeleteExpiredAsync(CancellationToken ct)
    {
        var cutoff = ExpiryCutoff();
        return db.ConsultationCases.Where(c => c.LastActivityAt < cutoff).ExecuteDeleteAsync(ct);
    }
}
