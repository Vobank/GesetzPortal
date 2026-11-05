using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using GesetzPortal.Infrastructure.EurLex;

/// <summary>Известное состояние актов ЕС (D45b): все документы акта в Бюро публикаций на дату проверки.</summary>
internal sealed record EurLexState(string CheckedOn, IReadOnlyList<EurLexActState> Acts);

internal sealed record EurLexActState(string Celex, string Abbreviation, IReadOnlyList<string> Known);

/// <summary>
/// Ежемесячная проверка актов ЕС (решение владельца 05.11.2026, D45b): не появились ли исправления (Berichtigung) или
/// изменения (новая сводная редакция) у загруженных актов. Сравнивает список документов каждого акта в Бюро публикаций
/// (SPARQL) с файлом <c>data/eu-acts.json</c>. Исправление только других языков немецкий текст не меняет — оно в отчёте, но
/// задачу не создаёт.
///   dotnet run --project tools/GesetzPortal.Eval -- eurlex-check data/eu-acts.json report.md          — код 3: есть новое
///   dotnet run --project tools/GesetzPortal.Eval -- eurlex-check data/eu-acts.json report.md --update — записать состояние
/// </summary>
internal static class EurLexCheck
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    public static async Task<int> RunAsync(string statePath, string reportPath, bool update)
    {
        var state = JsonSerializer.Deserialize<EurLexState>(await File.ReadAllTextAsync(statePath), Json)!;
        var client = new EurLexClient(EurLexClient.CreateHttpClient());
        var md = new StringBuilder();
        md.AppendLine("# Акты ЕС: новые исправления и изменения").AppendLine();
        md.AppendLine($"Прошлая проверка: {state.CheckedOn}. Сейчас: {DateTime.UtcNow:dd.MM.yyyy}.").AppendLine();
        var relevant = 0;
        var acts = new List<EurLexActState>();
        foreach (var act in state.Acts)
        {
            var versions = await client.QueryVersionsAsync(act.Celex, CancellationToken.None);
            acts.Add(act with { Known = versions });
            var fresh = versions.Except(act.Known, StringComparer.Ordinal).ToList();
            if (fresh.Count == 0) continue;
            md.AppendLine($"## {act.Abbreviation}").AppendLine();
            foreach (var celex in fresh)
            {
                var url = $"https://eur-lex.europa.eu/legal-content/DE/TXT/?uri=CELEX:{Uri.EscapeDataString(celex)}";
                if (celex.StartsWith('0'))
                {
                    relevant++;
                    md.AppendLine($"- **Новая сводная редакция** [{celex}]({url}) — акт изменён или в редакцию внесено исправление.");
                }
                else if (celex.Contains('('))
                {
                    var german = await client.DownloadXhtmlAsync(celex, CancellationToken.None) is not null;
                    if (german) relevant++;
                    md.AppendLine(german
                        ? $"- **Новое исправление на немецком** [{celex}]({url}) — меняет немецкий текст."
                        : $"- Исправление [{celex}]({url}) — только для других языков, немецкий текст не меняет.");
                }
                else md.AppendLine($"- [{celex}]({url})");
            }
            md.AppendLine();
        }
        if (relevant == 0) md.AppendLine("Изменений, которые касаются немецкого текста, нет.");
        else md.AppendLine("Что делать: Claude Code загружает акты заново (`Import:EurLex`, берётся последняя сводная редакция, "
            + "недостающие исправления применяются программой), сверяет ссылки из немецких законов и записывает, что изменилось; "
            + "затем `eurlex-check … --update`. Владелец решает, когда обновить сайт.");
        await File.WriteAllTextAsync(reportPath, md.ToString());
        if (update)
        {
            await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(new EurLexState(DateTime.UtcNow.ToString("dd.MM.yyyy"), acts), Json) + "\n");
            Console.WriteLine($"Состояние актов ЕС записано: {statePath}");
            return 0;
        }
        Console.WriteLine(relevant == 0 ? "Акты ЕС: новых немецких исправлений и изменений нет." : $"Акты ЕС: нового — {relevant}. Отчёт: {reportPath}");
        return relevant == 0 ? 0 : 3;
    }
}
