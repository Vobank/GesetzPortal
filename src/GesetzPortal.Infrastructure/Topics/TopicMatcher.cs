using GesetzPortal.Infrastructure.Search;

namespace GesetzPortal.Infrastructure.Topics;

/// <summary>
/// К какой из 8 тем относится вопрос (решение владельца 04.11.2026, D37) — по смыслу, только на своём сервере: вектор
/// вопроса (тот же, что у поиска) сравнивается с векторами тем (название, вступление и главные пункты на ru и de).
/// Тема засчитывается, если сходство не ниже <see cref="MinSimilarity"/> и заметно выше второй темы
/// (<see cref="MinMargin"/>). Векторы тем считаются один раз при первом вопросе.
/// </summary>
public sealed class TopicMatcher(TopicCatalog catalog, IEmbeddingClient embeddings)
{
    /// <summary>Порог сходства (косинус), подобран на вопросах плиток и посторонних вопросах — D37.</summary>
    public double MinSimilarity { get; init; } = 0.43;

    /// <summary>Насколько лучшая тема должна опережать вторую.</summary>
    public double MinMargin { get; init; } = 0.02;

    private IReadOnlyList<(Topic Topic, float[] Vector)>? _vectors;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public sealed record Match(Topic Topic, double Similarity, double Margin);

    /// <summary>
    /// Тексты темы для векторов, ru и de отдельно: название, вступление и главные пункты одним текстом. Пробовали
    /// отдельные векторы для пунктов и для «название + вступление» — хуже (чаще не та тема, D37). Вопросы плиток не
    /// используются — на них проверяется качество.
    /// </summary>
    public static IEnumerable<string> TextsFor(Topic t) =>
    [
        string.Join(" ", new[] { t.Title.Ru, t.Lead.Ru }.Concat(t.Points.Select(p => p.Ru))),
        string.Join(" ", new[] { t.Title.De, t.Lead.De }.Concat(t.Points.Select(p => p.De))),
    ];

    /// <summary>Лучшая тема для вектора вопроса или null (ниже порога, нет вектора, сервис векторов недоступен).</summary>
    public async Task<Match?> MatchAsync(IReadOnlyList<float>? query, CancellationToken ct)
    {
        if (query is null || query.Count == 0) return null;
        var vectors = await VectorsAsync(ct);
        if (vectors.Count == 0) return null;
        var scores = vectors.GroupBy(v => v.Topic.Slug)
            .Select(g => (g.First().Topic, Score: g.Max(v => Cosine(query, v.Vector))))
            .OrderByDescending(x => x.Score).ToList();
        var best = scores[0];
        var margin = best.Score - (scores.Count > 1 ? scores[1].Score : 0);
        return Decide(best.Score, margin, MinSimilarity, MinMargin) ? new Match(best.Topic, best.Score, margin) : null;
    }

    /// <summary>Засчитать тему: сходство не ниже порога и отрыв от второй темы.</summary>
    public static bool Decide(double similarity, double margin, double minSimilarity, double minMargin) =>
        similarity >= minSimilarity && margin >= minMargin;

    /// <summary>Все сходства по темам (для подбора порога).</summary>
    public async Task<IReadOnlyList<(string Slug, double Score)>> ScoresAsync(IReadOnlyList<float> query, CancellationToken ct) =>
        (await VectorsAsync(ct)).GroupBy(v => v.Topic.Slug)
            .Select(g => (g.Key, g.Max(v => Cosine(query, v.Vector)))).OrderByDescending(x => x.Item2).ToList();

    private async Task<IReadOnlyList<(Topic Topic, float[] Vector)>> VectorsAsync(CancellationToken ct)
    {
        if (_vectors is { } ready) return ready;
        await _lock.WaitAsync(ct);
        try
        {
            if (_vectors is { } again) return again;
            var items = catalog.Topics.SelectMany(t => TextsFor(t).Select(text => (Topic: t, Text: text))).ToList();
            try
            {
                var vectors = await embeddings.EmbedAsync(items.Select(i => i.Text).ToList(), ct);
                _vectors = [.. items.Select((item, i) => (item.Topic, vectors[i]))];
            }
            catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException && !ct.IsCancellationRequested)
            {
                return [];   // без Ollama темы не определяются; поиск работает как обычно
            }
            return _vectors;
        }
        finally { _lock.Release(); }
    }

    public static double Cosine(IReadOnlyList<float> a, IReadOnlyList<float> b)
    {
        double dot = 0, na = 0, nb = 0;
        for (var i = 0; i < Math.Min(a.Count, b.Count); i++) { dot += a[i] * b[i]; na += a[i] * a[i]; nb += b[i] * b[i]; }
        return na == 0 || nb == 0 ? 0 : dot / Math.Sqrt(na * nb);
    }
}
