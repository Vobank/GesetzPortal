using GesetzPortal.Infrastructure.Search;

namespace GesetzPortal.Tests.Search;

/// <summary>Транслит и неправильная раскладка → кириллица перед поиском (S17, 07.11.2026): общие правила, без модели.</summary>
public class ScriptNormalizerTests
{
    [Fact]
    public void Wrong_layout_inside_russian_text_becomes_latin_translit_then_cyrillic()
    {
        // Из вопроса владельца: «Срещ ег ьщоуыср ылфыфек ефлоу зщ ещьн» — латиница, набранная в русской раскладке
        var text = "Больница заброшена уже очень довно. Срещ ег ьщоуыср ылфыфек ефлоу зщ ещьн, что в друг чтото произайдет.";
        var fixedLayout = ScriptNormalizer.FixLayout(text);
        Assert.NotNull(fixedLayout);
        Assert.Contains("Chto tu mojesch skasatr takje po tomy", fixedLayout);
        Assert.StartsWith("Больница заброшена уже очень довно.", fixedLayout); // обычный русский текст не тронут
        var normalized = ScriptNormalizer.Normalize(text)!;
        Assert.Contains("что ту можеш", normalized.ToLowerInvariant());
        Assert.Contains("также по том", normalized); // «tomy»: y — и «ы», и «у»; не угадываем
        Assert.DoesNotContain("ьщоуыср", normalized);
    }

    [Fact]
    public void Russian_translit_question_becomes_cyrillic()
    {
        var q = "Sm,otri? ja tyt interesyjus odnim woprosom o tom? skolko mojna perebivat v germanii? esli ja begenez&";
        var result = ScriptNormalizer.Normalize(q)!;
        Assert.Contains("я тыт", result);
        Assert.Contains("одним вопросом", result);
        Assert.Contains("сколко можна", result);
        Assert.Contains("если я", result);
    }

    [Fact]
    public void Translit_school_question_becomes_cyrillic()
    {
        // Вопрос владельца o4-7: по исходному тексту надпись «право земель» не срабатывала (S20)
        var result = ScriptNormalizer.Normalize("Chto mojno sdelot? esli moi deti ne chodad v schkoly vb germanie i obazan li on tzda tochno hodit.")!;
        Assert.Contains("дети", result);
        Assert.Contains("школ", result);
    }

    [Theory]
    [InlineData("Halo? schau mal ich wertde z/b/ an der StreaSE VON POLI ZEI GESTOPT/ uND MEINE FRSAGE IST? WAS DURFDEN SIE MACHEN")]
    [InlineData("Was werde ich bekommen? wenn ich in der Stadt bin bisschen zu schnell gefahreen")]
    [InlineData("Мой друг ехал в трамвае и тут вдруг зашли контролёры, у него не было билета")]
    [InlineData("Жильё, щедрость, объявление, съезд — обычные русские слова с ж, щ, ъ, ы, ь")]
    [InlineData("Сколько стоит Kindergeld в Германии?")]
    public void German_and_normal_russian_stay_unchanged(string text) => Assert.Null(ScriptNormalizer.Normalize(text));

    [Theory]
    [InlineData("moj", "мой")]
    [InlineData("mojno", "можно")]
    [InlineData("chto", "что")]
    [InlineData("moja", "моя")]
    [InlineData("shkola", "школа")]
    [InlineData("takje", "также")]
    [InlineData("jesli", "если")]
    public void Translit_words(string latin, string cyrillic) =>
        Assert.Equal($"я {cyrillic} тут", ScriptNormalizer.Transliterate($"ja {latin} tut"));
}

/// <summary>
/// Ложные срабатывания (S17): из всех текстов вопросов, тем и глоссария в репозитории (12 языков, в том числе украинский —
/// в нём много щ, ж, ь) меняются только вопросы, помеченные «транслит» или «раскладка».
/// </summary>
public class ScriptNormalizerFalsePositiveTests
{
    [Fact]
    public void Only_tagged_questions_are_changed()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "GesetzPortal.slnx"))) dir = dir.Parent;
        var texts = new List<string>();
        var tagged = new HashSet<string>();
        void Walk(System.Text.Json.JsonElement e)
        {
            switch (e.ValueKind)
            {
                case System.Text.Json.JsonValueKind.String when e.GetString()!.Length > 15: texts.Add(e.GetString()!); break;
                case System.Text.Json.JsonValueKind.Array: foreach (var x in e.EnumerateArray()) Walk(x); break;
                case System.Text.Json.JsonValueKind.Object:
                    if (e.TryGetProperty("tags", out _) && e.TryGetProperty("question", out var q)) tagged.Add(q.GetString()!);
                    foreach (var p in e.EnumerateObject()) Walk(p.Value);
                    break;
            }
        }
        var files = Directory.GetFiles(Path.Combine(dir.FullName, "tests", "GesetzPortal.Tests", "Search"), "*.json")
            .Concat(Directory.GetFiles(Path.Combine(dir.FullName, "tools", "GesetzPortal.Eval", "data"), "*.json"))
            .Append(Path.Combine(dir.FullName, "src", "GesetzPortal.Infrastructure", "Topics", "topics.json"))
            .Append(Path.Combine(dir.FullName, "src", "GesetzPortal.Infrastructure", "Glossary", "glossary.json"));
        foreach (var f in files)
            Walk(System.Text.Json.JsonDocument.Parse(File.ReadAllText(f),
                new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true }).RootElement);
        Assert.True(texts.Count > 1000, $"текстов: {texts.Count}");
        var changed = texts.Distinct().Where(t => ScriptNormalizer.Normalize(t) is not null).ToList();
        Assert.All(changed, t => Assert.Contains(t, tagged));
        Assert.Equal(3, changed.Count);
    }
}
