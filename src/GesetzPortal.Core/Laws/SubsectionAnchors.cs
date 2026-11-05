namespace GesetzPortal.Core.Laws;

/// <summary>
/// Якоря абзацев на странице нормы («abs-3»). Номер абзаца не всегда уникален: в официальном тексте § 31 AsylG два
/// абзаца «(3)», в приложениях (Anlage) нумерация начинается заново. Текст не меняется, а якоря делаются уникальными:
/// первый абзац с номером — «abs-3» (как в <see cref="Citation.UrlFor"/>), следующие с тем же номером — «abs-3-2», «abs-3-3».
/// </summary>
public static class SubsectionAnchors
{
    public static IReadOnlyList<string?> For(IEnumerable<string?> numbers)
    {
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        var result = new List<string?>();
        foreach (var number in numbers)
        {
            if (number is null) { result.Add(null); continue; }
            var count = seen[number] = seen.GetValueOrDefault(number) + 1;
            var id = "abs-" + Uri.EscapeDataString(number);
            result.Add(count == 1 ? id : $"{id}-{count}");
        }
        return result;
    }
}
