using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Infrastructure.Topics;
using GesetzPortal.Tests.Search;
using GesetzPortal.Web.Components.Pages;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace GesetzPortal.Tests.Reading;

/// <summary>Темы (пункт 4.4): файл topics.json, структура по решению владельца, нормы — в базе.</summary>
public class TopicTests(ITestOutputHelper output)
{
    private static readonly TopicCatalog Catalog = new();

    [Fact]
    public void Topics_match_the_home_tiles() =>
        Assert.Equal(HomePage.Topics.Order(), Catalog.Topics.Select(t => t.Key).Order());

    [Fact]
    public void Each_topic_has_the_owner_structure()
    {
        foreach (var t in Catalog.Topics)
        {
            Assert.InRange(t.Points.Count, 4, 7);
            Assert.NotEmpty(t.Deadlines);
            Assert.NotEmpty(t.Help);
            foreach (var text in new[] { t.Title, t.Lead }.Concat(t.Deadlines).Concat(t.Points))
            {
                Assert.False(string.IsNullOrWhiteSpace(text.Ru), t.Slug);
                Assert.False(string.IsNullOrWhiteSpace(text.De), t.Slug);
            }
            // Каждый срок и каждый пункт «Главного» — со ссылкой на норму (решение владельца, пункт 3)
            Assert.All(t.Deadlines.Concat(t.Points), p => Assert.NotEmpty(p.Refs));
        }
    }

    [Fact]
    public void Norm_references_are_well_formed() =>
        Assert.All(Catalog.Topics.SelectMany(t => t.AllRefs).Concat(TopicCatalog.BeratungshilfeRefs), r =>
            Assert.Matches(@"^[a-z0-9-]+ [0-9a-z]+( [0-9a-z]+)?$", r));

    [Fact]
    public void Grundsicherungsgeld_and_owner_wording_are_used()
    {
        var jobcenter = Catalog.Find("jobcenter")!;
        Assert.Contains("Grundsicherungsgeld (до 30 июня 2026 — Bürgergeld; в письмах до конца 2026 года может ещё стоять «Bürgergeld»)", jobcenter.Lead.Ru);
        Assert.StartsWith("Сроки очень короткие", Catalog.Find("asyl")!.Alert!.Ru);
        Assert.True(Catalog.Find("post-vom-amt")!.Stepwise);
    }

    /// <summary>Живая проверка: все нормы тем есть в базе, и ни у одной нет редакции новее даты сверки.</summary>
    [SearchQualityFact]
    public async Task All_topic_norms_exist_and_are_unchanged()
    {
        var connection = Environment.GetEnvironmentVariable("GESETZPORTAL_DB")
            ?? "Host=localhost;Port=5432;Database=gesetzportal;Username=gesetzportal;Password=dev_password_change_me";
        await using var db = new GesetzPortalDbContext(new DbContextOptionsBuilder<GesetzPortalDbContext>()
            .UseNpgsql(connection, npgsql => npgsql.UseVector()).Options);
        var norms = new TopicNorms(db, Catalog);
        var problems = new List<string>();
        foreach (var topic in Catalog.Topics)
        {
            var review = await norms.NeedsReviewAsync(topic, CancellationToken.None);
            problems.AddRange(review.Select(r => $"{topic.Slug}: {r}"));
            output.WriteLine($"{topic.Slug}: норм {topic.AllRefs.Count()}, проверка: {(review.Count == 0 ? "не нужна" : string.Join("; ", review))}");
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }
}
