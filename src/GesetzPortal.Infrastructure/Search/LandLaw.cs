using System.Text.Json;
using GesetzPortal.Infrastructure.Topics;

namespace GesetzPortal.Infrastructure.Search;

/// <summary>Официальный портал законов земли (Q27): адрес и как проверен («ok» — открыт, «robots» — программам закрыт).</summary>
public sealed record LandPortal(string State, string Url, string Checked);

/// <summary>Тема, которую регулируют в основном законы земель (Q27); <see cref="Federal"/> — федеральные нормы рядом.</summary>
public sealed record LandTopic(string Key, string De, string Ru, string TextDe, string TextRu, IReadOnlyList<string> Federal)
{
    public string Name(string lang) => lang == "ru" ? Ru : De;

    /// <summary>«stvo/36» (как адрес на сайте) → «stvo 36» (как в справочнике тем, <c>TopicNormRef.Parse</c>).</summary>
    public static string TopicRef(string federal) => federal.Replace('/', ' ');
}

/// <summary>Справочник «право земель» из <c>Search/land-law.json</c> (Q27, решение владельца 07.11.2026).</summary>
public sealed class LandLawCatalog
{
    public IReadOnlyList<LandPortal> Portals { get; }
    public IReadOnlyList<LandTopic> Topics { get; }

    public LandLawCatalog()
    {
        using var stream = typeof(LandLawCatalog).Assembly.GetManifestResourceStream("GesetzPortal.Infrastructure.Search.land-law.json")!;
        using var json = JsonDocument.Parse(stream);
        var root = json.RootElement;
        Portals = [.. root.GetProperty("portals").EnumerateArray().Select(p =>
            new LandPortal(p.GetProperty("state").GetString()!, p.GetProperty("url").GetString()!, p.GetProperty("checked").GetString()!))];
        Topics = [.. root.GetProperty("topics").EnumerateArray().Select(t => new LandTopic(
            t.GetProperty("key").GetString()!, t.GetProperty("de").GetString()!, t.GetProperty("ru").GetString()!,
            t.GetProperty("textDe").GetString()!, t.GetProperty("textRu").GetString()!,
            [.. t.GetProperty("federal").EnumerateArray().Select(f => f.GetString()!)]))];
    }
}

/// <summary>
/// Вопрос о праве земель? (Q27) — как темы сайта (D37): вектор вопроса (тот же, что у поиска) сравнивается с векторами
/// описаний тем (de и ru отдельно). Засчитывается при сходстве не ниже <see cref="MinSimilarity"/> и отрыве от второй
/// темы <see cref="MinMargin"/>. Без Ollama — не определяется (поиск работает как обычно).
/// </summary>
public sealed class LandLawMatcher(LandLawCatalog catalog, IEmbeddingClient embeddings)
{
    /// <summary>Порог сходства — по замеру (land-law-eval): ложное «это право земель» хуже пропуска.</summary>
    public double MinSimilarity { get; init; } = 0.60;
    public double MinMargin { get; init; } = 0.02;

    private IReadOnlyList<(LandTopic Topic, float[] Vector)>? _vectors;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public sealed record Match(LandTopic Topic, double Similarity, double Margin);

    public async Task<Match?> MatchAsync(IReadOnlyList<float>? query, CancellationToken ct)
    {
        if (query is null || query.Count == 0) return null;
        var scores = await ScoresAsync(query, ct);
        if (scores.Count == 0) return null;
        var margin = scores[0].Score - (scores.Count > 1 ? scores[1].Score : 0);
        return TopicMatcher.Decide(scores[0].Score, margin, MinSimilarity, MinMargin) ? new Match(scores[0].Topic, scores[0].Score, margin) : null;
    }

    /// <summary>Сходство с каждой темой, по убыванию (для подбора порога).</summary>
    public async Task<IReadOnlyList<(LandTopic Topic, double Score)>> ScoresAsync(IReadOnlyList<float> query, CancellationToken ct) =>
        [.. (await VectorsAsync(ct)).GroupBy(v => v.Topic.Key)
            .Select(g => (g.First().Topic, Score: g.Max(v => TopicMatcher.Cosine(query, v.Vector))))
            .OrderByDescending(x => x.Score)];

    private async Task<IReadOnlyList<(LandTopic Topic, float[] Vector)>> VectorsAsync(CancellationToken ct)
    {
        if (_vectors is { } ready) return ready;
        await _lock.WaitAsync(ct);
        try
        {
            if (_vectors is { } again) return again;
            var items = catalog.Topics.SelectMany(t => new[] { (Topic: t, Text: t.TextRu), (Topic: t, Text: t.TextDe) }).ToList();
            try
            {
                var vectors = await embeddings.EmbedAsync(items.Select(i => i.Text).ToList(), ct);
                _vectors = [.. items.Select((item, i) => (item.Topic, vectors[i]))];
            }
            catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException && !ct.IsCancellationRequested)
            {
                return [];
            }
            return _vectors;
        }
        finally { _lock.Release(); }
    }
}
