using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using GesetzPortal.Ai.Consultation;
using Npgsql;

/// <summary>
/// Короткие русские заголовки для норм без заголовка (S16, предложение 1; решение владельца 06.11.2026): у VwGO, SGG, GG,
/// StAG и др. в официальном тексте заголовков нет, и русский «паспорт» нормы для поиска — только номер. Локальная модель
/// (gemma, Ollama, бесплатно) читает немецкий текст нормы и пишет заголовок 3–8 слов. Только для поиска (паспорт), на сайте
/// не показывается; все — «не проверено». Уже записанные заголовки не перезаписываются.
///   dotnet run --project tools/GesetzPortal.Eval -- norm-titles &lt;norm-titles-ru.json&gt; &lt;закон,закон,…&gt;
/// </summary>
static partial class NormTitlesCommand
{
    private const string Prompt = """
        Du bist Redakteur einer Gesetzessammlung. Du bekommst den Wortlaut einer deutschen Vorschrift ohne amtliche Überschrift.
        Schreibe eine kurze Überschrift AUF RUSSISCH (3 bis 8 Wörter), die den Inhalt sachlich benennt — so wie eine
        Überschrift in einer Gesetzesausgabe, z. B. «Срок подачи возражения», «Право на убежище», «Условия натурализации».
        Keine Bewertung, keine Nummer der Vorschrift, keine Anführungszeichen, kein Punkt am Ende. Antworte nur mit der Überschrift.
        """;

    public static async Task<int> RunAsync(string connection, string file, string lawList)
    {
        var laws = lawList.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var root = File.Exists(file) ? JsonNode.Parse(await File.ReadAllTextAsync(file))!.AsObject() : new JsonObject();
        root["meta"] = new JsonObject
        {
            ["note"] = "Короткие русские заголовки для норм без официального заголовка — только для поиска (паспорт нормы, S16), на сайте не показываются. Составлены локальной моделью по тексту нормы, НЕ ПРОВЕРЕНО.",
            ["model"] = "gemma4:12b (Ollama, локально)",
            ["updated"] = DateTime.UtcNow.ToString("yyyy-MM-dd"),
        };
        var titles = root["titles"] as JsonObject ?? new JsonObject();
        root["titles"] = titles;

        var model = new OllamaChatModel(OllamaChatModel.CreateHttpClient(new ConsultationOptions()), new ConsultationOptions
        {
            Model = "gemma4:12b", Think = "false", Temperature = 0, MaxAnswerTokens = 40, ContextTokens = 4096,
        });

        await using var conn = new NpgsqlConnection(connection);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand("""
            SELECT l."Slug", n."Number", l."Title", string_agg(s."Text", ' ' ORDER BY s."Order")
            FROM "Norms" n
            JOIN "Laws" l ON l."Id" = n."LawId"
            JOIN "NormVersions" v ON v."NormId" = n."Id" AND v."ValidTo" IS NULL AND NOT v."IsRepealed"
            JOIN "Subsections" s ON s."NormVersionId" = v."Id"
            WHERE l."Slug" = ANY(@laws) AND (n."Title" IS NULL OR n."Title" = '') AND n."Number" IS NOT NULL
            GROUP BY l."Slug", n."Number", l."Title", n."Order"
            ORDER BY l."Slug", n."Order"
            """, conn);
        cmd.Parameters.AddWithValue("laws", laws);
        var norms = new List<(string Key, string Law, string Text)>();
        await using (var rd = await cmd.ExecuteReaderAsync())
            while (await rd.ReadAsync()) norms.Add(($"{rd.GetString(0)}/{rd.GetString(1)}", rd.GetString(2), rd.GetString(3)));

        int done = 0, skipped = 0, bad = 0;
        foreach (var (key, law, text) in norms)
        {
            if (titles.ContainsKey(key)) { skipped++; continue; }
            if (Regex.IsMatch(text.Trim(), @"^\(?(weggefallen|aufgehoben)\)?\.?$", RegexOptions.IgnoreCase)) { skipped++; continue; }
            var user = $"Gesetz: {law}\nVorschrift ({key.Split('/')[1]}):\n{(text.Length > 2500 ? text[..2500] + " …" : text)}";
            var reply = await model.CompleteAsync(Prompt, user, CancellationToken.None);
            var title = Clean(reply.Text);
            if (title is null) { bad++; Console.WriteLine($"{key}: непригоден ответ «{reply.Text.Trim()}»"); continue; }
            titles[key] = title;
            done++;
            if (done % 25 == 0)
            {
                Console.WriteLine($"{done} … {key}: {title}");
                await SaveAsync(file, root);
            }
        }
        await SaveAsync(file, root);
        Console.WriteLine($"Норм без заголовка: {norms.Count}; новых заголовков {done}, уже были или отменены {skipped}, непригодных {bad}");
        return bad > 0 ? 3 : 0;
    }

    /// <summary>Одна строка кириллицей, 2–12 слов, без кавычек и точки в конце; иначе — непригоден.</summary>
    public static string? Clean(string reply)
    {
        var line = reply.Trim().Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? "";
        line = line.Trim('"', '«', '»', '“', '„', '*', ' ').TrimEnd('.');
        var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
        if (words is < 2 or > 12 || line.Length > 100 || !Cyrillic().IsMatch(line) || Latin().Matches(line).Count > 3) return null;
        return line;
    }

    private static async Task SaveAsync(string file, JsonObject root)
    {
        var options = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All) };
        await File.WriteAllTextAsync(file, root.ToJsonString(options) + "\n", new UTF8Encoding(false));
    }

    [GeneratedRegex(@"\p{IsCyrillic}")] private static partial Regex Cyrillic();
    [GeneratedRegex(@"[A-Za-z]+")] private static partial Regex Latin();
}
