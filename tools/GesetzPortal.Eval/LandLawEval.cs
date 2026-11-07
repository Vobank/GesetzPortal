using System.Text;
using System.Text.Json;
using GesetzPortal.Infrastructure.Search;

/// <summary>
/// Подбор порога «вопрос о праве земель» (Q27): вопросы о праве земель (land-law-questions.json) должны получать свою тему,
/// федеральные вопросы (все наборы, кроме набора владельца) — не получать никакую. Ложное «это право земель» хуже пропуска.
///   dotnet run --project tools/GesetzPortal.Eval -- land-law-eval &lt;отчёт.md&gt; &lt;land-law-questions.json&gt; &lt;федеральные.json&gt; …
/// </summary>
static class LandLawEval
{
    public static async Task<int> RunAsync(IEmbeddingClient embeddings, string reportPath, string positivesFile, IEnumerable<string> negativeFiles)
    {
        var matcher = new LandLawMatcher(new LandLawCatalog(), embeddings);
        var positives = JsonDocument.Parse(await File.ReadAllTextAsync(positivesFile)).RootElement.EnumerateArray()
            .Select(q => (Topic: q.GetProperty("topic").GetString()!, Text: q.GetProperty("question").GetString()!)).ToList();
        var negatives = new List<string>();
        foreach (var f in negativeFiles)
            Collect(JsonDocument.Parse(await File.ReadAllTextAsync(f), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip }).RootElement, negatives);
        negatives = [.. negatives.Distinct()];

        async Task<(string Key, double Score, double Margin)> Best(string text)
        {
            var vector = (await embeddings.EmbedAsync([text], CancellationToken.None))[0];
            var scores = await matcher.ScoresAsync(vector, CancellationToken.None);
            return (scores[0].Topic.Key, scores[0].Score, scores[0].Score - scores[1].Score);
        }
        var pos = new List<(string Topic, string Text, string Key, double Score, double Margin)>();
        foreach (var (topic, text) in positives) { var b = await Best(text); pos.Add((topic, text, b.Key, b.Score, b.Margin)); }
        var neg = new List<(string Text, string Key, double Score, double Margin)>();
        foreach (var text in negatives) { var b = await Best(text); neg.Add((text, b.Key, b.Score, b.Margin)); }

        var sb = new StringBuilder($"# Порог «право земель» (Q27)\n\nВопросов о праве земель: {pos.Count}, федеральных: {neg.Count}. Отрыв от второй темы ≥ 0,02.\n\n");
        sb.Append("| Порог | Верная тема | Не та тема | Пропуск | Федеральных с темой земель (ложно) |\n|---|---|---|---|---|\n");
        foreach (var t in Enumerable.Range(0, 13).Select(i => 0.50 + i * 0.02))
        {
            bool Hit(double s, double m) => TopicDecide(s, m, t);
            var right = pos.Count(p => Hit(p.Score, p.Margin) && p.Key == p.Topic);
            var wrong = pos.Count(p => Hit(p.Score, p.Margin) && p.Key != p.Topic);
            var false_ = neg.Count(n => Hit(n.Score, n.Margin));
            sb.Append($"| {t:F2} | {right} | {wrong} | {pos.Count - right - wrong} | {false_} |\n");
        }
        sb.Append("\n## Федеральные вопросы с наибольшим сходством\n\n| Сходство | Тема | Вопрос |\n|---|---|---|\n");
        foreach (var n in neg.OrderByDescending(n => n.Score).Take(15))
            sb.Append($"| {n.Score:F3} | {n.Key} | {n.Text.Replace("|", "/")[..Math.Min(110, n.Text.Length)]} |\n");
        sb.Append("\n## Вопросы о праве земель с наименьшим сходством\n\n| Сходство | Нужно / найдено | Вопрос |\n|---|---|---|\n");
        foreach (var p in pos.OrderBy(p => p.Score).Take(12))
            sb.Append($"| {p.Score:F3} | {p.Topic} / {p.Key} | {p.Text} |\n");
        await File.WriteAllTextAsync(reportPath, sb.ToString());
        Console.WriteLine(sb.ToString().Split("\n## ")[0]);
        return 0;
    }

    private static bool TopicDecide(double score, double margin, double threshold) =>
        GesetzPortal.Infrastructure.Topics.TopicMatcher.Decide(score, margin, threshold, 0.02);

    private static void Collect(JsonElement e, List<string> into)
    {
        if (e.ValueKind == JsonValueKind.Array) foreach (var x in e.EnumerateArray()) Collect(x, into);
        else if (e.ValueKind == JsonValueKind.Object)
        {
            if (e.TryGetProperty("question", out var q) && q.ValueKind == JsonValueKind.String) into.Add(q.GetString()!);
            else if (e.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String) into.Add(t.GetString()!);
            else foreach (var p in e.EnumerateObject()) Collect(p.Value, into);
        }
    }
}
