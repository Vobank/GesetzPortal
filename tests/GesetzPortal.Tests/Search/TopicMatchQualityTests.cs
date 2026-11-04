using System.Text.Json;
using GesetzPortal.Infrastructure.Search;
using GesetzPortal.Infrastructure.Topics;
using Xunit.Abstractions;

namespace GesetzPortal.Tests.Search;

/// <summary>
/// Тема вопроса по смыслу (D37), живая проверка (нужна Ollama с bge-m3): вопросы плиток на 12 языках должны попадать в
/// свою тему, посторонние — почти никогда ни в какую. Печатает распределение для подбора порога.
/// </summary>
public class TopicMatchQualityTests(ITestOutputHelper output)
{
    [Fact]
    public void Decision_needs_similarity_and_margin()
    {
        Assert.True(TopicMatcher.Decide(0.60, 0.05, 0.50, 0.02));
        Assert.False(TopicMatcher.Decide(0.45, 0.10, 0.50, 0.02));   // далеко от всех тем
        Assert.False(TopicMatcher.Decide(0.60, 0.01, 0.50, 0.02));   // две темы почти одинаково близки
    }

    [SearchQualityFact]
    public async Task Tile_questions_find_their_topic_and_unrelated_questions_do_not()
    {
        var options = new EmbeddingOptions();
        var client = new OllamaEmbeddingClient(OllamaEmbeddingClient.CreateHttpClient(options), options);
        var catalog = new TopicCatalog();
        var matcher = new TopicMatcher(catalog, client);
        var byKey = catalog.Topics.ToDictionary(t => t.Key);

        var tiles = SearchQualityTests.TopicQuestions().ToList();   // «ru-Housing_Q1» …
        var path = Path.Combine(AppContext.BaseDirectory, "Search", "relevance-questions.json");
        using var doc = JsonDocument.Parse(await File.ReadAllTextAsync(path));
        var unrelated = doc.RootElement.GetProperty("unrelated").EnumerateArray().Select(e => e.GetProperty("text").GetString()!).ToList();

        var tileRows = new List<(string Lang, bool Right, double Score, double Margin)>();
        foreach (var (id, text) in tiles)
        {
            var key = id.Split('-', 2)[1].Split('_')[0];
            var vector = (await client.EmbedAsync([text], CancellationToken.None))[0];
            var scores = await matcher.ScoresAsync(vector, CancellationToken.None);
            tileRows.Add((id.Split('-')[0], scores[0].Slug == byKey[key].Slug, scores[0].Score, scores[0].Score - scores[1].Score));
        }
        var unrelatedRows = new List<(double Score, double Margin)>();
        foreach (var text in unrelated)
        {
            var scores = await matcher.ScoresAsync((await client.EmbedAsync([text], CancellationToken.None))[0], CancellationToken.None);
            unrelatedRows.Add((scores[0].Score, scores[0].Score - scores[1].Score));
        }

        foreach (var t in new[] { 0.40, 0.42, 0.43, 0.44, 0.45, 0.50 })
        {
            var shown = tileRows.Where(r => TopicMatcher.Decide(r.Score, r.Margin, t, matcher.MinMargin)).ToList();
            var right = shown.Count(r => r.Right);
            var wrongTopic = shown.Count - right;
            var ruDe = tileRows.Where(r => r.Lang is "ru" or "de").Count(r => r.Right && TopicMatcher.Decide(r.Score, r.Margin, t, matcher.MinMargin));
            var falseUnrelated = unrelatedRows.Count(r => TopicMatcher.Decide(r.Score, r.Margin, t, matcher.MinMargin));
            output.WriteLine(FormattableString.Invariant(
                $"порог {t:F2}: плитки — верно {right} из {tileRows.Count}, не та тема {wrongTopic}; ru+de верно {ruDe} из {tileRows.Count(r => r.Lang is "ru" or "de")}; посторонние с темой {falseUnrelated} из {unrelatedRows.Count}"));
        }
        output.WriteLine(FormattableString.Invariant($"верная тема первой (без порога): {tileRows.Count(r => r.Right)} из {tileRows.Count}"));

        // При выбранном пороге: в ru и de почти все плитки — в свою тему, не та тема — редко, посторонние — почти никогда
        var chosen = tileRows.Where(r => TopicMatcher.Decide(r.Score, r.Margin, matcher.MinSimilarity, matcher.MinMargin)).ToList();
        Assert.True(chosen.Count(r => !r.Right) <= tileRows.Count / 20, "слишком часто не та тема");
        Assert.True(unrelatedRows.Count(r => TopicMatcher.Decide(r.Score, r.Margin, matcher.MinSimilarity, matcher.MinMargin)) <= 2,
            "посторонние вопросы получают тему");
    }
}
