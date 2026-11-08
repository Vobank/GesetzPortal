using System.Security.Cryptography;
using GesetzPortal.Core.Feedback;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Infrastructure.Reading;

/// <summary>Вопросы «Не нашли? Отправить вопрос» (Q26): сохранить с кодом удаления, список для владельца, удаление.</summary>
public sealed class MissedQueryStore(GesetzPortalDbContext db, TimeProvider time)
{
    /// <summary>Сколько хранится вопрос (как сообщения об ошибке, D27).</summary>
    public static readonly TimeSpan Retention = TimeSpan.FromDays(183);

    /// <summary>Буквы кода удаления: без похожих (0/O, 1/I/L).</summary>
    private const string CodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    /// <summary>Сохранить вопрос; вернуть код удаления.</summary>
    public async Task<string> AddAsync(string text, string languageCode, MissedQueryKind kind, IEnumerable<string> shownNorms, CancellationToken ct)
    {
        var norms = string.Join("; ", shownNorms.Where(n => n.Length is > 0 and <= 60).Take(10));
        var query = new MissedQuery
        {
            Text = text.Length > MissedQueryConfiguration.MaxTextLength ? text[..MissedQueryConfiguration.MaxTextLength] : text,
            LanguageCode = languageCode,
            Kind = kind,
            ShownNorms = norms.Length == 0 ? null : norms.Length > MissedQueryConfiguration.MaxNormsLength ? norms[..MissedQueryConfiguration.MaxNormsLength] : norms,
            DeleteCode = NewCode(),
            CreatedAt = time.GetUtcNow(),
        };
        db.MissedQueries.Add(query);
        await db.SaveChangesAsync(ct);
        return query.DeleteCode;
    }

    public static string NewCode() =>
        string.Concat(Enumerable.Range(0, MissedQueryConfiguration.CodeLength).Select(_ => CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)]));

    /// <summary>Код в виде, как его вписал человек: «k7q2-xpma» → «K7Q2XPMA».</summary>
    public static string NormalizeCode(string? code) =>
        new((code ?? "").ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());

    public async Task<IReadOnlyList<MissedQuery>> ListAsync(int limit, CancellationToken ct) =>
        await db.MissedQueries.AsNoTracking().OrderByDescending(q => q.CreatedAt).ThenByDescending(q => q.Id).Take(limit).ToListAsync(ct);

    public Task<int> CountAsync(CancellationToken ct) => db.MissedQueries.CountAsync(ct);

    /// <summary>Удалить по коду (просьба человека, Art. 17 DSGVO); true — был такой вопрос.</summary>
    public async Task<bool> DeleteByCodeAsync(string code, CancellationToken ct)
    {
        var normalized = NormalizeCode(code);
        return normalized.Length == MissedQueryConfiguration.CodeLength
            && await db.MissedQueries.Where(q => q.DeleteCode == normalized).ExecuteDeleteAsync(ct) > 0;
    }

    public Task<int> DeleteAsync(long id, CancellationToken ct) => db.MissedQueries.Where(q => q.Id == id).ExecuteDeleteAsync(ct);

    /// <summary>Старше <see cref="Retention"/> — удалить (импортёр, раз в неделю).</summary>
    public Task<int> DeleteOldAsync(CancellationToken ct)
    {
        var limit = time.GetUtcNow() - Retention;
        return db.MissedQueries.Where(q => q.CreatedAt < limit).ExecuteDeleteAsync(ct);
    }
}
