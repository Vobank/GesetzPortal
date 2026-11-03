using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Infrastructure.Reading;

/// <summary>
/// Переводы немецких заголовков норм и законов на язык интерфейса (Q22): ключ — нормализованный немецкий текст.
/// Для немецкого интерфейса переводов нет.
/// </summary>
public sealed partial class TitleTranslations(GesetzPortalDbContext db)
{
    /// <summary>Нормализация: пробелы по краям и подряд — как один пробел.</summary>
    public static string Normalize(string text) => SpacesRegex().Replace(text.Trim(), " ");

    /// <summary>SHA-256 нормализованного текста, шестнадцатеричный, 64 знака.</summary>
    public static string Hash(string text) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Normalize(text))));

    /// <summary>Переводы для этих немецких текстов: немецкий текст → перевод (только найденные).</summary>
    public async Task<IReadOnlyDictionary<string, string>> GetAsync(string languageCode, IEnumerable<string?> germanTexts, CancellationToken ct)
    {
        if (languageCode == "de") return new Dictionary<string, string>();
        var byHash = germanTexts.OfType<string>().Where(t => t.Trim().Length > 0).Distinct()
            .GroupBy(Hash).ToDictionary(g => g.Key, g => g.ToList());
        if (byHash.Count == 0) return new Dictionary<string, string>();

        var result = new Dictionary<string, string>();
        foreach (var chunk in byHash.Keys.Chunk(2000))
        {
            var rows = await db.TitleTranslations.AsNoTracking()
                .Where(t => t.LanguageCode == languageCode && chunk.Contains(t.SourceHash))
                .Select(t => new { t.SourceHash, t.Text })
                .ToListAsync(ct);
            foreach (var row in rows)
                foreach (var text in byHash[row.SourceHash])
                    result[text] = row.Text;
        }
        return result;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpacesRegex();
}
