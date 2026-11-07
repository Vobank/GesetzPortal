using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using GesetzPortal.Infrastructure.Search;
using Xunit.Abstractions;

namespace GesetzPortal.Tests.Search;

/// <summary>Вопросы о праве земель (Q27, решение владельца 07.11.2026).</summary>
public class LandLawTests(ITestOutputHelper output)
{
    [Fact]
    public void Catalog_has_16_official_portals_and_topics_with_valid_federal_refs()
    {
        var catalog = new LandLawCatalog();
        Assert.Equal(16, catalog.Portals.Count);
        Assert.All(catalog.Portals, p => Assert.StartsWith("https://", p.Url));
        Assert.All(catalog.Portals, p => Assert.Contains(p.Checked, new[] { "ok", "robots" }));
        Assert.True(catalog.Topics.Count >= 12);
        Assert.All(catalog.Topics.SelectMany(t => t.Federal), r => Assert.Matches(@"^[a-z0-9-]+/[a-z0-9-]+$", r));
        // Школа — федерального права нет (Art. 7 GG — только надзор): вместо случайных норм «Подходящих федеральных норм нет»
        Assert.Empty(catalog.Topics.Single(t => t.Key == "schule").Federal);
        Assert.Contains("stvo/36", catalog.Topics.Single(t => t.Key == "polizei").Federal);
    }

    /// <summary>
    /// Определение по смыслу (нужна Ollama): вопросы о праве земель (land-law-questions.json) — своя тема, федеральные
    /// вопросы наборов (кроме набора владельца — на нём не настраиваем) — почти никогда. Замер 07.11.2026: при пороге 0,60 —
    /// верная тема 32 из 45, ложно 1 из 153.
    /// </summary>
    [SearchQualityFact]
    public async Task Land_law_topics_are_found_and_federal_questions_mostly_not()
    {
        var options = new EmbeddingOptions();
        var client = new OllamaEmbeddingClient(OllamaEmbeddingClient.CreateHttpClient(options), options);
        var matcher = new LandLawMatcher(new LandLawCatalog(), client);
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "GesetzPortal.slnx"))) dir = dir.Parent;
        var positives = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir.FullName, "tests", "GesetzPortal.Tests", "Search", "land-law-questions.json")))
            .RootElement.EnumerateArray().Select(q => (Topic: q.GetProperty("topic").GetString()!, Text: q.GetProperty("question").GetString()!)).ToList();
        var right = 0;
        foreach (var (topic, text) in positives)
            if ((await matcher.MatchAsync((await client.EmbedAsync([text], default))[0], default))?.Topic.Key == topic) right++;
        var negatives = new[] { "owner-questions-2026-11-01.json", "control-2026-11-06.json", "control3-2026-11-06.json" }
            .SelectMany(f => JsonDocument.Parse(File.ReadAllText(Path.Combine(dir.FullName, "tools", "GesetzPortal.Eval", "data", f)))
                .RootElement.EnumerateArray().Select(q => q.GetProperty("question").GetString()!)).ToList();
        var falsePositives = 0;
        foreach (var text in negatives)
            if (await matcher.MatchAsync((await client.EmbedAsync([text], default))[0], default) is { } m) { falsePositives++; output.WriteLine($"ложно: {m.Topic.Key} {m.Similarity:F3} {text}"); }
        output.WriteLine($"верная тема {right} из {positives.Count}, ложно {falsePositives} из {negatives.Count}");
        Assert.True(right >= 30, $"верная тема {right} из {positives.Count}");
        Assert.True(falsePositives <= 1, $"ложно {falsePositives}");
    }

    /// <summary>
    /// Транслит (S20): исправленный текст o4-7 ближе к теме «школа», чем исходный (0,593 против 0,576; порог 0,60 пока не
    /// набирается — known-issues); федеральный вопрос транслитом (o4-6, «сколько можно пробыть беженцу») правом земель не
    /// становится ни по исходному, ни по исправленному тексту.
    /// </summary>
    [SearchQualityFact]
    public async Task Translit_question_is_closer_to_land_topic_after_normalization()
    {
        var options = new EmbeddingOptions();
        var client = new OllamaEmbeddingClient(OllamaEmbeddingClient.CreateHttpClient(options), options);
        var matcher = new LandLawMatcher(new LandLawCatalog(), client);
        async Task<IReadOnlyList<float>> VectorAsync(string text) => (await client.EmbedAsync([text], default))[0];

        const string school = "Chto mojno sdelot? esli moi deti ne chodad v schkoly vb germanie i obazan li on tzda tochno hodit.";
        var before = (await matcher.ScoresAsync(await VectorAsync(school), default)).First(s => s.Topic.Key == "schule").Score;
        var after = await matcher.ScoresAsync(await VectorAsync(ScriptNormalizer.Normalize(school)!), default);
        Assert.Equal("schule", after[0].Topic.Key);
        Assert.True(after[0].Score > before, $"после {after[0].Score:F3}, до {before:F3}");

        const string refugee = "Sm,otri? ja tyt interesyjus odnim woprosom o tom? skolko mojna perebivat v germanii? esli ja begenez&";
        Assert.Null(await matcher.MatchAsync(await VectorAsync(refugee), default));
        Assert.Null(await matcher.MatchAsync(await VectorAsync(ScriptNormalizer.Normalize(refugee)!), default));
    }
}

public class LandLawDbTests
{
    /// <summary>Все федеральные нормы тем права земель есть в базе (иначе ссылка в надписи пропадёт или страница упадёт).</summary>
    [GesetzPortal.Tests.Translation.DbFact]
    public async Task All_federal_refs_resolve_in_the_database()
    {
        var connection = Environment.GetEnvironmentVariable("GESETZPORTAL_DB")
            ?? "Host=localhost;Port=5432;Database=gesetzportal;Username=gesetzportal;Password=dev_password_change_me";
        await using var db = new GesetzPortal.Infrastructure.Persistence.GesetzPortalDbContext(
            new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<GesetzPortal.Infrastructure.Persistence.GesetzPortalDbContext>()
                .UseNpgsql(connection, o => o.UseVector()).Options);
        var refs = new LandLawCatalog().Topics.SelectMany(t => t.Federal).Select(LandTopic.TopicRef).Distinct().ToList();
        var resolved = await new GesetzPortal.Infrastructure.Topics.TopicNorms(db, new GesetzPortal.Infrastructure.Topics.TopicCatalog())
            .ResolveAsync(refs, default);
        Assert.Equal(refs.Count, resolved.Count);
    }
}
