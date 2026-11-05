using System.Net;
using GesetzPortal.Infrastructure.Editorial;
using GesetzPortal.Web.Editorial;
using Microsoft.AspNetCore.Http;

namespace GesetzPortal.Tests.Editorial;

/// <summary>Редакционная проверка (D46): отметка «проверено» — в реестр D42, замечания — в файл; доступ только локально.</summary>
public sealed class EditorialStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "gp-editorial-" + Guid.NewGuid().ToString("N"));

    public EditorialStoreTests()
    {
        var registry = Path.Combine(_root, "src", "GesetzPortal.Infrastructure", "Editorial");
        Directory.CreateDirectory(registry);
        File.WriteAllText(Path.Combine(registry, "editorial-reviews.json"), "// шапка\n{\n  \"reviews\": []\n}\n");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Mark_reviewed_writes_the_d42_registry_and_keeps_the_header()
    {
        var store = new EditorialStore(_root);
        var text = EditorialTexts.Find(AiContentKind.Glossary, "Kündigung", "ru")!;
        store.MarkReviewed(text, new DateOnly(2026, 11, 5));
        store.MarkReviewed(text, new DateOnly(2026, 11, 6));   // повтор — одна запись, новая дата
        Assert.StartsWith("// шапка", File.ReadAllText(store.RegistryPath));
        var review = Assert.Single(store.Reviews().All);
        Assert.Equal(new DateOnly(2026, 11, 6), review.Date);
        // Та же отметка, что видит сайт: отпечаток частей текста
        Assert.Equal(new DateOnly(2026, 11, 6), store.Reviews().ReviewedOn(AiContentKind.Glossary, "Kündigung", "ru", text.Parts));
    }

    [Fact]
    public void Remarks_are_saved_with_the_text_fingerprint()
    {
        var store = new EditorialStore(_root);
        var text = EditorialTexts.Find(AiContentKind.Letter, "mieterhoehung", "ru")!;
        store.AddRemark(text, "  Проверить срок  ", new DateOnly(2026, 11, 5));
        var remark = Assert.Single(store.Remarks());
        Assert.Equal(("letter", "mieterhoehung", "ru", "Проверить срок", text.Hash, false),
            (remark.Kind, remark.TextId, remark.Lang, remark.Text, remark.TextHash, remark.Done));
        Assert.True(File.Exists(Path.Combine(_root, "docs", "editorial", "remarks.json")));
    }

    [Fact]
    public void Catalog_covers_all_kinds_in_ru_and_de()
    {
        var all = EditorialTexts.All();
        Assert.Equal(43, all.Count(t => t.Kind == AiContentKind.Letter && t.Lang == "ru"));
        Assert.Equal(460, all.Count(t => t.Kind == AiContentKind.TestExplanation && t.Lang == "de"));
        Assert.Equal(300, all.Count(t => t.Kind == AiContentKind.Glossary && t.Lang == "ru"));
        Assert.All(all, t => Assert.Equal(EditorialReviews.Hash(t.Parts), t.Hash));
    }

    [Theory]
    [InlineData("127.0.0.1", true, true, true)]
    [InlineData("::1", true, true, true)]
    [InlineData("192.168.1.20", true, true, false)]   // не с этого компьютера
    [InlineData("127.0.0.1", false, true, false)]     // выключено настройкой (рабочий сайт)
    [InlineData("127.0.0.1", true, false, false)]     // нет репозитория (сервер)
    public void Only_local_and_only_when_enabled(string ip, bool enabled, bool hasRepository, bool expected)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(ip);
        var repository = new EditorialRepository(hasRepository ? new EditorialStore(_root) : null);
        Assert.Equal(expected, EditorialAccess.Allowed(context, new EditorialOptions { Enabled = enabled }, repository));
    }
}
