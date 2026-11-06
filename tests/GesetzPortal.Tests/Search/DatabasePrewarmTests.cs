using System.Text.Json;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Infrastructure.Search;
using GesetzPortal.Tests.Translation;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Tests.Search;

/// <summary>Прогрев индексов поиска при запуске (D49a, решение владельца 06.11.2026).</summary>
public class DatabasePrewarmTests
{
    [Fact]
    public void Production_prewarms_search_indexes_and_development_does_not()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "GesetzPortal.slnx"))) dir = dir.Parent;
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir.FullName, "src", "GesetzPortal.Web", "appsettings.Production.json")),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        Assert.True(json.RootElement.GetProperty("Search").GetProperty("PrewarmOnStart").GetBoolean());
        Assert.False(new SearchOptions().PrewarmOnStart);
        Assert.Contains("IX_SubsectionEmbeddings_Embedding", DatabasePrewarm.Relations);
    }

    [DbFact]
    public async Task Prewarm_reads_the_search_indexes_of_the_development_database()
    {
        var connection = Environment.GetEnvironmentVariable("GESETZPORTAL_DB")
            ?? "Host=localhost;Port=5432;Database=gesetzportal;Username=gesetzportal;Password=dev_password_change_me";
        await using var db = new GesetzPortalDbContext(new DbContextOptionsBuilder<GesetzPortalDbContext>()
            .UseNpgsql(connection, o => o.UseVector()).Options);
        var megabytes = await DatabasePrewarm.RunAsync(db, CancellationToken.None);
        Assert.True(megabytes > 1000, $"прочитано {megabytes} МБ");
    }
}
