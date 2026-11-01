using System.Text.RegularExpressions;
using System.Xml.Linq;
using GesetzPortal.Core.Localization;

namespace GesetzPortal.Tests.Web;

/// <summary>Строки интерфейса на 12 языках (шаг 7): полнота, подстановки, пометка непроверенных переводов.</summary>
public partial class InterfaceStringsTests
{
    private sealed record Entry(string Value, string? Comment);

    private static Dictionary<string, Entry> Load(string code)
    {
        var suffix = code == SupportedLanguages.German.Code ? "" : "." + code;
        var path = Path.Combine(AppContext.BaseDirectory, "WebResources", $"SharedResource{suffix}.resx");
        return XDocument.Load(path).Root!.Elements("data").ToDictionary(
            d => (string)d.Attribute("name")!,
            d => new Entry((string?)d.Element("value") ?? "", (string?)d.Element("comment")));
    }

    public static TheoryData<string> Languages => [.. SupportedLanguages.All.Select(l => l.Code)];

    // Переводы де/en/ru сделаны вместе с сайтом (шаг 4); остальные 9 — Claude Code, шаг 7, не проверены носителем языка
    private static readonly HashSet<string> CheckedWithSite = ["de", "en", "ru"];

    [Theory]
    [MemberData(nameof(Languages))]
    public void Every_language_has_every_string(string code)
    {
        var german = Load("de");
        var strings = Load(code);
        Assert.Equal(german.Keys.Order(), strings.Keys.Order());
        // Пустая строка допустима только там, где она пустая и в немецком (GermanTextNote — на немецкой странице не нужна)
        Assert.All(strings.Where(s => s.Value.Value.Length == 0), s => Assert.Equal("", german[s.Key].Value));
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void Placeholders_match_english(string code)
    {
        var english = Load("en");
        foreach (var (key, entry) in Load(code))
            Assert.True(Placeholders(english[key].Value).SetEquals(Placeholders(entry.Value)), $"{code}: {key}");
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void Claude_translations_are_marked_unreviewed(string code)
    {
        if (CheckedWithSite.Contains(code)) return;
        Assert.All(Load(code), s => Assert.Equal("не проверено", s.Value.Comment));
    }

    private static HashSet<string> Placeholders(string value) => [.. PlaceholderRegex().Matches(value).Select(m => m.Value)];

    [GeneratedRegex(@"\{\d+\}")]
    private static partial Regex PlaceholderRegex();
}
