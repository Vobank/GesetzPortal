using GesetzPortal.Infrastructure.Translation;

namespace GesetzPortal.Tests.Translation;

/// <summary>Резервная копия переводов заголовков (D41): постоянный порядок, полный круг «выгрузка — загрузка», только недостающие.</summary>
public class TitleTranslationBackupTests
{
    private static TitleTranslationRow Row(string lang, string law, string hash, string text = "Перевод") =>
        new(lang, law, hash, "Kündigung", text, "claude-sonnet-5-5", new DateTimeOffset(2026, 11, 3, 10, 0, 0, TimeSpan.Zero), false);

    [Fact]
    public void Format_SortsStablyAndRoundTrips()
    {
        var rows = new[] { Row("ru", "bgb", "b"), Row("en", "bgb", "a"), Row("ru", "aufenthg", "c", "Текст «в кавычках»\nи строка") };
        var lines = TitleTranslationBackup.Format(rows).ToList();
        Assert.Equal(lines, TitleTranslationBackup.Format(rows.Reverse()).ToList());
        Assert.All(lines, l => Assert.DoesNotContain('\n', l));
        var parsed = TitleTranslationBackup.Parse(lines);
        Assert.Equal(["en", "ru", "ru"], parsed.Select(r => r.LanguageCode));
        Assert.Equal("aufenthg", parsed[1].LawSlug);
        Assert.Equal("Текст «в кавычках»\nи строка", parsed[1].Text);
        Assert.Equal(rows[0].CreatedAt, parsed[2].CreatedAt);
    }

    [Fact]
    public void Missing_KeepsExistingUntouched()
    {
        var rows = new[] { Row("ru", "bgb", "a", "из файла"), Row("ru", "bgb", "b"), Row("ru", "bgb", "b") };
        var existing = new HashSet<(string, string, string)> { ("ru", "bgb", "a") };
        var missing = TitleTranslationBackup.Missing(rows, existing);
        Assert.Equal("b", Assert.Single(missing).SourceHash);
    }
}

/// <summary>
/// Сохранность данных (D41): всё, что сделано вручную или за деньги, лежит в репозитории файлами для заливки в базу.
/// Тест ломается, если файл удалён или стал заметно меньше.
/// </summary>
public class DataSafetyTests
{
    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "GesetzPortal.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Не найден корень репозитория (GesetzPortal.slnx).");
    }

    [Theory]
    [InlineData("data/title-translations.jsonl.gz")]
    [InlineData("src/GesetzPortal.Infrastructure/Glossary/glossary.json")]
    [InlineData("src/GesetzPortal.Infrastructure/Glossary/synonyms.json")]
    [InlineData("src/GesetzPortal.Infrastructure/Topics/topics.json")]
    [InlineData("src/GesetzPortal.Infrastructure/Learning/einbuergerungstest.json")]
    [InlineData("src/GesetzPortal.Infrastructure/Letters/letters.json")]
    [InlineData("src/GesetzPortal.Infrastructure/Areas/law-areas.json")]
    [InlineData("src/GesetzPortal.Infrastructure/Search/norm-titles-ru.json")]
    public void BackupFileExists(string path) =>
        Assert.True(new FileInfo(Path.Combine(Root(), path)) is { Exists: true, Length: > 1000 }, path);

    [Fact]
    public void TitleTranslations_AllPaidRowsInBackup()
    {
        using var file = File.OpenRead(Path.Combine(Root(), "data/title-translations.jsonl.gz"));
        using var gzip = new System.IO.Compression.GZipStream(file, System.IO.Compression.CompressionMode.Decompress);
        using var reader = new StreamReader(gzip);
        var lines = new List<string>();
        while (reader.ReadLine() is { } line) lines.Add(line);
        var rows = TitleTranslationBackup.Parse(lines);
        Assert.True(rows.Count >= 80_582, $"переводов в резервной копии: {rows.Count}");
        Assert.Equal(rows.Count, rows.Select(r => (r.LanguageCode, r.LawSlug, r.SourceHash)).Distinct().Count());
        Assert.All(rows, r => Assert.False(string.IsNullOrWhiteSpace(r.Text)));
    }
}
