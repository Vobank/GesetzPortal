using System.Text.Json;
using System.Text.RegularExpressions;

namespace GesetzPortal.Ai.Translation;

/// <summary>
/// Правила перевода заголовков (<c>translation-glossary.json</c>, решение владельца 03.11.2026): если в заголовке есть
/// слово по шаблону (и закон подходит), модель получает подсказку — «Leistungen = пособия, выплаты (не «услуги»)»,
/// «Land = федеральная земля». Дополняют глоссарий сайта и важнее его.
/// </summary>
public sealed class TranslationGlossary
{
    public sealed record Rule(string Id, Regex Pattern, IReadOnlyList<string> LawPrefixes, IReadOnlyDictionary<string, string> Hint)
    {
        /// <summary>Правило касается заголовка: слово есть, закон подходит (по адресу закона или сокращению в подсказке).</summary>
        public bool AppliesTo(TitleSource source)
        {
            if (!Pattern.IsMatch(source.Text)) return false;
            if (LawPrefixes.Count == 0) return true;
            var law = (source.LawSlug ?? source.Statute ?? source.Context).Trim().ToLowerInvariant();
            return LawPrefixes.Any(p => law.StartsWith(p, StringComparison.Ordinal));
        }
    }

    public IReadOnlyList<Rule> Rules { get; }

    public TranslationGlossary(IReadOnlyList<Rule> rules) => Rules = rules;

    public static TranslationGlossary Empty { get; } = new([]);

    /// <summary>Правила из файла в сборке.</summary>
    public static TranslationGlossary Load()
    {
        using var stream = typeof(TranslationGlossary).Assembly
            .GetManifestResourceStream("GesetzPortal.Ai.Translation.translation-glossary.json")
            ?? throw new InvalidOperationException("translation-glossary.json не найден в сборке");
        var items = JsonSerializer.Deserialize<List<Item>>(stream, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
        }) ?? [];
        return new([.. items.Select(i => new Rule(i.Id, new Regex(i.Pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
            [.. i.LawPrefixes.Select(p => p.ToLowerInvariant())], i.Hint))]);
    }

    /// <summary>Подсказки для пакета на языке перевода: правила, которые касаются хотя бы одного заголовка.</summary>
    public IReadOnlyList<string> HintsFor(IReadOnlyList<TitleSource> batch, string languageCode) =>
        [.. Rules.Where(r => batch.Any(r.AppliesTo)).Select(r => r.Hint.GetValueOrDefault(languageCode)).OfType<string>()];

    /// <summary>Есть ли правило для заголовка (для повторного перевода таких заголовков).</summary>
    public bool Covers(TitleSource source) => Rules.Any(r => r.AppliesTo(source));

    private sealed class Item
    {
        public string Id { get; set; } = "";
        public string Pattern { get; set; } = "";
        public List<string> LawPrefixes { get; set; } = [];
        public Dictionary<string, string> Hint { get; set; } = [];
    }
}
