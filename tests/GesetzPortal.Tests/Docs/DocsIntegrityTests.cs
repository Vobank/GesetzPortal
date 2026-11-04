namespace GesetzPortal.Tests.Docs;

/// <summary>
/// Документы проекта не пустые и не обрезаны (D38). Повод — 04.11.2026 decisions.md ушёл в коммит пустым из-за ошибки
/// скрипта. Сравнение с прошлой версией делают <c>.githooks/pre-commit</c> и GitHub Actions (<c>tools/check-docs.sh</c>);
/// этот тест — страховка без git: каждый .md непустой, главные документы не короче нижней границы и на месте их разделы.
/// </summary>
public class DocsIntegrityTests
{
    private static readonly DirectoryInfo Root = FindRoot();

    private static DirectoryInfo FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "GesetzPortal.slnx"))) dir = dir.Parent;
        return dir ?? throw new InvalidOperationException("Не найден корень репозитория (GesetzPortal.slnx).");
    }

    public static TheoryData<string> MarkdownFiles()
    {
        var data = new TheoryData<string>();
        foreach (var f in Directory.EnumerateFiles(Path.Combine(Root.FullName, "docs"), "*.md", SearchOption.AllDirectories).Order())
            data.Add(Path.GetRelativePath(Root.FullName, f).Replace('\\', '/'));
        data.Add("CLAUDE.md");
        return data;
    }

    [Theory]
    [MemberData(nameof(MarkdownFiles))]
    public void Every_document_has_text(string path)
    {
        var text = File.ReadAllText(Path.Combine(Root.FullName, path));
        Assert.False(string.IsNullOrWhiteSpace(text), $"{path} пуст");
    }

    /// <summary>
    /// Нижние границы — примерно половина размера на 04.11.2026 (в байтах); документы только растут, поэтому граница не мешает
    /// обычной правке, а обрезанный файл ловит. Разделы — те, на которые ссылаются CLAUDE.md и roadmap.
    /// </summary>
    [Theory]
    [InlineData("docs/decisions.md", 120_000, "## 7. Открытые вопросы")]
    [InlineData("docs/decisions.md", 120_000, "### D1. Три режима")]
    [InlineData("docs/roadmap.md", 24_000, "Шаг 8. Режим обучения")]
    [InlineData("docs/known-issues.md", 22_000, "## Поиск, ИИ, сайт")]
    [InlineData("CLAUDE.md", 10_000, "## Текущий шаг")]
    public void Main_documents_keep_size_and_sections(string path, int minBytes, string section)
    {
        var file = new FileInfo(Path.Combine(Root.FullName, path));
        Assert.True(file.Exists, $"{path} нет");
        Assert.True(file.Length >= minBytes, $"{path}: {file.Length} байт, ожидалось не меньше {minBytes}");
        Assert.Contains(section, File.ReadAllText(file.FullName));
    }
}
