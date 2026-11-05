using GesetzPortal.Infrastructure;

namespace GesetzPortal.Tests.Importer;

/// <summary>Файлы из командной строки импортёра — от корня репозитория (ночь 06.11.2026).</summary>
public class RepositoryPathsTests
{
    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "GesetzPortal.slnx"))) dir = dir.Parent;
        return dir.FullName;
    }

    [Fact]
    public void Relative_path_from_project_folder_goes_to_repository_root() =>
        Assert.Equal(Path.Combine(Root(), "data", "title-translations.jsonl.gz"),
            RepositoryPaths.Resolve(Path.Combine("data", "title-translations.jsonl.gz"), Path.Combine(Root(), "src", "GesetzPortal.Importer")));

    [Fact]
    public void Rooted_path_is_kept()
    {
        var full = Path.Combine(Path.GetTempPath(), "x.jsonl.gz");
        Assert.Equal(full, RepositoryPaths.Resolve(full));
    }

    [Fact]
    public void Without_repository_relative_to_start_folder()
    {
        var start = Path.Combine(Path.GetTempPath(), "gp-no-repo-" + Guid.NewGuid().ToString("N"));
        Assert.Equal(Path.Combine(start, "report.md"), RepositoryPaths.Resolve("report.md", start));
    }
}
