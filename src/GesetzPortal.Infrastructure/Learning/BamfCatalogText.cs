using System.Text;
using System.Text.RegularExpressions;
using GesetzPortal.Core.Learning;

namespace GesetzPortal.Infrastructure.Learning;

/// <summary>Вопрос из текста PDF BAMF: Id как в каталоге, текст вопроса, 4 варианта, подпись к картинке.</summary>
public sealed record BamfQuestion(string Id, string Question, IReadOnlyList<string> Options, string? Caption);

/// <summary>Отличие нового PDF BAMF от нашего каталога: вопрос, часть («Frage», «Antwort 2», «fehlt», «neu») и тексты.</summary>
public sealed record CatalogDifference(string Id, string Part, string? Ours, string? Bamf);

/// <summary>
/// Разбор текста PDF BAMF «Gesamtfragenkatalog» (вывод <c>pdftotext -enc UTF-8</c> без <c>-layout</c>) и сравнение с
/// каталогом — для ежемесячной проверки новой версии PDF (решение владельца 04.11.2026, E2). Страницы разделены символом
/// перевода страницы, варианты ответа отмечены квадратиком (U+F0A3; у картинок — U+25A1), задачи — «Aufgabe N».
/// </summary>
public static partial class BamfCatalogText
{
    public static IReadOnlyList<BamfQuestion> Parse(string text)
    {
        var body = PageNumberRegex().Replace(text, " ").Replace('\f', ' ');
        body = PictureLabelRegex().Replace(body, " ");
        var result = new List<BamfQuestion>();
        string? state = null;
        var marks = HeaderOrTaskRegex().Matches(body);
        for (var i = 0; i < marks.Count; i++)
        {
            var m = marks[i];
            if (m.Groups["part"].Success)
            {
                state = m.Groups["part"].Value == "II" ? Clean(m.Groups["state"].Value) : null;
                continue;
            }
            var end = i + 1 < marks.Count ? marks[i + 1].Index : body.Length;
            var chunk = body[(m.Index + m.Length)..end];
            var pieces = chunk.Split(['', '□']);
            var question = LeadingNumberRegex().Replace(Clean(pieces[0]), "");
            string? caption = null;
            if (CaptionRegex().Match(question) is { Success: true } c)
            {
                caption = Clean(c.Groups[1].Value);
                question = question[..c.Index].TrimEnd();
            }
            var number = int.Parse(m.Groups["n"].Value);
            if (state is not null && !EinbuergerungstestCatalog.States.Any(s => s.Name == state))
                throw new FormatException($"Неизвестная земля в PDF BAMF: «{state}»");
            result.Add(new BamfQuestion(EinbuergerungstestCatalog.IdFor(state, number), question,
                [.. pieces.Skip(1).Select(Clean)], caption));
        }
        return result;
    }

    /// <summary>
    /// Отпечаток вопроса BAMF (E12): SHA-256 нормализованного текста вопроса и вариантов, первые 16 знаков. В каталоге
    /// хранятся только отпечатки, не тексты BAMF (§§ 87a–87c UrhG); по ним ежемесячная проверка находит изменённые вопросы.
    /// </summary>
    public static string Fingerprint(string question, IReadOnlyList<string> options)
    {
        var text = Normalize(question) + '\n' + string.Join('\n', options.Select(Normalize));
        return Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];
    }

    public static IReadOnlyDictionary<string, string> Fingerprints(IEnumerable<BamfQuestion> questions) =>
        questions.GroupBy(q => q.Id).ToDictionary(g => g.Key, g => Fingerprint(g.Last().Question, g.Last().Options));

    /// <summary>
    /// Что изменилось в новом PDF BAMF по сравнению с отпечатками каталога: «geändert» (текст нового PDF — в Bamf, наш текст
    /// — в Ours), «neu», «fehlt».
    /// </summary>
    public static IReadOnlyList<CatalogDifference> CompareFingerprints(IReadOnlyList<TestQuestion> catalog,
        IReadOnlyDictionary<string, string> known, IReadOnlyList<BamfQuestion> bamf)
    {
        var ours = catalog.ToDictionary(q => q.Id);
        var parsed = bamf.GroupBy(q => q.Id).ToDictionary(g => g.Key, g => g.Last());
        var result = new List<CatalogDifference>();
        foreach (var (id, fingerprint) in known)
        {
            ours.TryGetValue(id, out var our);
            if (!parsed.TryGetValue(id, out var theirs))
                result.Add(new CatalogDifference(id, "fehlt", our?.Question, null));
            else if (Fingerprint(theirs.Question, theirs.Options) != fingerprint)
                result.Add(new CatalogDifference(id, "geändert", Line(our?.Question, our?.Options), Line(theirs.Question, theirs.Options)));
        }
        result.AddRange(parsed.Values.Where(q => !known.ContainsKey(q.Id))
            .Select(q => new CatalogDifference(q.Id, "neu", null, Line(q.Question, q.Options))));
        return [.. result.OrderBy(d => d.Id, StringComparer.Ordinal)];
    }

    private static string? Line(string? question, IReadOnlyList<string>? options) =>
        question is null ? null : question + " — " + string.Join(" / ", options ?? []);

    public static string Normalize(string s)
    {
        var sb = new StringBuilder(s.Normalize(NormalizationForm.FormC));
        sb.Replace('„', '"').Replace('“', '"').Replace('”', '"').Replace(",,", "\"").Replace("…", "...")
            .Replace('–', '-').Replace('—', '-').Replace('’', '\'');
        var t = SlashRegex().Replace(sb.ToString(), "/");
        t = PictureOptionRegex().Replace(t.Trim(), "$1");
        return SpacesRegex().Replace(t, " ").Trim();
    }

    private static string Clean(string s) => SpacesRegex().Replace(s.Normalize(NormalizationForm.FormC), " ").Trim();

    [GeneratedRegex(@"Seite \d+ von \d+")]
    private static partial Regex PageNumberRegex();

    [GeneratedRegex(@"(?m)^Bild \d\s*$")]
    private static partial Regex PictureLabelRegex();

    [GeneratedRegex(@"Teil (?<part>I|II) (?:Allgemeine Fragen|Fragen für das Bundesland (?<state>[^\n]+))\n|Aufgabe (?<n>\d+)\s")]
    private static partial Regex HeaderOrTaskRegex();

    [GeneratedRegex(@"^\d+\.\s+")]
    private static partial Regex LeadingNumberRegex();

    [GeneratedRegex(@"\s*((?:©|In Anlehnung an ).*)$")]
    private static partial Regex CaptionRegex();

    [GeneratedRegex(@"\s*/\s*")]
    private static partial Regex SlashRegex();

    [GeneratedRegex(@"^Bild (\d)$")]
    private static partial Regex PictureOptionRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpacesRegex();
}
