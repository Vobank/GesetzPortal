using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Infrastructure.Reading;

/// <summary>
/// Переводы немецких заголовков норм и законов на язык интерфейса (Q22): ключ — нормализованный немецкий текст и закон.
/// Перевод для закона (с учётом закона и раздела, ядро) важнее общего. Для немецкого интерфейса переводов нет.
/// </summary>
public sealed partial class TitleTranslations(GesetzPortalDbContext db)
{
    /// <summary>Нормализация: пробелы по краям и подряд — как один пробел.</summary>
    public static string Normalize(string text) => SpacesRegex().Replace(text.Trim(), " ");

    /// <summary>SHA-256 нормализованного текста, шестнадцатеричный, 64 знака.</summary>
    public static string Hash(string text) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Normalize(text))));

    /// <summary>
    /// Переводы для этих немецких текстов: немецкий текст → перевод (только найденные). <paramref name="lawSlug"/> — закон,
    /// на странице которого заголовки (оглавление, норма): его перевод важнее общего.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, string>> GetAsync(string languageCode, IEnumerable<string?> germanTexts,
        CancellationToken ct, string? lawSlug = null)
    {
        var byLaw = await GetForLawsAsync(languageCode, germanTexts.Select(t => (lawSlug ?? "", t)), ct);
        return byLaw.ToDictionary(kv => kv.Key.Text, kv => kv.Value);
    }

    /// <summary>Переводы заголовков из разных законов (результаты поиска): (закон, немецкий текст) → перевод.</summary>
    public async Task<IReadOnlyDictionary<(string LawSlug, string Text), string>> GetForLawsAsync(string languageCode,
        IEnumerable<(string LawSlug, string? Text)> titles, CancellationToken ct)
    {
        var result = new Dictionary<(string, string), string>();
        if (languageCode == "de") return result;
        var wanted = titles.Where(t => t.Text is { } x && x.Trim().Length > 0).Select(t => (t.LawSlug, Text: t.Text!)).Distinct().ToList();
        var byHash = wanted.GroupBy(t => Hash(t.Text)).ToDictionary(g => g.Key, g => g.ToList());
        if (byHash.Count == 0) return result;
        var slugs = wanted.Select(t => t.LawSlug).Where(s => s != "").Distinct().ToList();

        foreach (var chunk in byHash.Keys.Chunk(2000))
        {
            var rows = await db.TitleTranslations.AsNoTracking()
                .Where(t => t.LanguageCode == languageCode && chunk.Contains(t.SourceHash) && (t.LawSlug == "" || slugs.Contains(t.LawSlug)))
                .Select(t => new { t.SourceHash, t.LawSlug, t.Text })
                .ToListAsync(ct);
            // Сначала общие, потом переводы для закона — они перезаписывают общие
            foreach (var row in rows.OrderBy(r => r.LawSlug == "" ? 0 : 1))
                foreach (var title in byHash[row.SourceHash].Where(t => row.LawSlug == "" || t.LawSlug == row.LawSlug))
                    result[title] = row.Text;
        }
        return result;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpacesRegex();
}
