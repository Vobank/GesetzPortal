using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;

namespace GesetzPortal.Infrastructure.Editorial;

/// <summary>
/// Замечание владельца к тексту ИИ (D46): что сказал, к какому тексту (и его отпечатку на тот момент), когда; «Учтено» —
/// когда Claude Code исправил текст по замечанию.
/// </summary>
public sealed record EditorialRemark(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("textId")] string TextId,
    [property: JsonPropertyName("lang")] string Lang,
    [property: JsonPropertyName("date")] DateOnly Date,
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("textHash")] string TextHash,
    [property: JsonPropertyName("done")] bool Done = false);

public sealed record EditorialRemarkFile([property: JsonPropertyName("remarks")] IReadOnlyList<EditorialRemark> Remarks);

/// <summary>
/// Файлы редакционной проверки в репозитории (D46): реестр проверок D42
/// (<c>src/GesetzPortal.Infrastructure/Editorial/editorial-reviews.json</c> — та же отметка «проверено», что у команды
/// <c>editorial-review</c>) и замечания владельца (<c>docs/editorial/remarks.json</c> — их читает и учитывает Claude Code).
/// Только для локальной работы: на сервере репозитория нет.
/// </summary>
public sealed class EditorialStore(string repositoryRoot)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    private readonly Lock _lock = new();

    public string RegistryPath => Path.Combine(repositoryRoot, "src", "GesetzPortal.Infrastructure", "Editorial", "editorial-reviews.json");

    public string RemarksPath => Path.Combine(repositoryRoot, "docs", "editorial", "remarks.json");

    /// <summary>Корень репозитория: вверх от папки до файла GesetzPortal.slnx; null — не найден (например, на сервере).</summary>
    public static string? FindRepositoryRoot(string start)
    {
        var dir = new DirectoryInfo(start);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "GesetzPortal.slnx"))) dir = dir.Parent;
        return dir?.FullName;
    }

    public EditorialReviews Reviews()
    {
        lock (_lock) return File.Exists(RegistryPath) ? EditorialReviews.Parse(File.ReadAllText(RegistryPath)) : new([]);
    }

    /// <summary>Отметить текст проверенным: отпечаток текущего текста и дата (прежняя отметка того же текста заменяется).</summary>
    public void MarkReviewed(EditorialText text, DateOnly date, string? note = null)
    {
        lock (_lock)
        {
            var reviews = Reviews().All.Where(r => !(r.Kind == text.Kind && r.Id == text.Id && r.Lang == text.Lang)).ToList();
            reviews.Add(new EditorialReview(text.Kind, text.Id, text.Lang, text.Hash, date, note));
            WriteRegistry(RegistryPath, reviews);
        }
    }

    /// <summary>Записать реестр: шапка с пояснением (строки «//») сохраняется, записи — по порядку.</summary>
    public static void WriteRegistry(string path, IEnumerable<EditorialReview> reviews)
    {
        var header = File.Exists(path) ? File.ReadAllLines(path).TakeWhile(l => l.StartsWith("//", StringComparison.Ordinal)).ToList() : [];
        var ordered = reviews.OrderBy(r => r.Kind, StringComparer.Ordinal).ThenBy(r => r.Lang, StringComparer.Ordinal)
            .ThenBy(r => r.Id, StringComparer.Ordinal).ToList();
        var body = JsonSerializer.Serialize(new EditorialReviewFile(ordered), Json);
        File.WriteAllText(path, string.Join('\n', header) + (header.Count > 0 ? "\n" : "") + body + "\n");
    }

    public IReadOnlyList<EditorialRemark> Remarks()
    {
        lock (_lock)
            return File.Exists(RemarksPath)
                ? JsonSerializer.Deserialize<EditorialRemarkFile>(File.ReadAllText(RemarksPath), Json)?.Remarks ?? []
                : [];
    }

    public EditorialRemark AddRemark(EditorialText text, string remark, DateOnly date)
    {
        lock (_lock)
        {
            var all = Remarks().ToList();
            var item = new EditorialRemark(Guid.NewGuid().ToString("N")[..8], text.Kind, text.Id, text.Lang, date, remark.Trim(), text.Hash);
            all.Add(item);
            Directory.CreateDirectory(Path.GetDirectoryName(RemarksPath)!);
            File.WriteAllText(RemarksPath, JsonSerializer.Serialize(new EditorialRemarkFile(all), Json) + "\n");
            return item;
        }
    }
}
