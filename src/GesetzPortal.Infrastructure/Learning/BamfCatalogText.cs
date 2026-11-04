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
    /// Отличия PDF от каталога после выравнивания мелочей (кавычки, многоточие, пробелы у «/», «Bild N» ↔ «N»). Порядок —
    /// как в каталоге; вопросы, которых нет в одном из источников, — частью «fehlt» / «neu».
    /// </summary>
    public static IReadOnlyList<CatalogDifference> Compare(IReadOnlyList<TestQuestion> catalog, IReadOnlyList<BamfQuestion> bamf)
    {
        var byId = bamf.GroupBy(q => q.Id).ToDictionary(g => g.Key, g => g.Last());
        var result = new List<CatalogDifference>();
        foreach (var ours in catalog)
        {
            if (!byId.Remove(ours.Id, out var theirs))
            {
                result.Add(new CatalogDifference(ours.Id, "fehlt", ours.Question, null));
                continue;
            }
            if (Normalize(ours.Question) != Normalize(theirs.Question))
                result.Add(new CatalogDifference(ours.Id, "Frage", ours.Question, theirs.Question));
            for (var i = 0; i < Math.Max(ours.Options.Count, theirs.Options.Count); i++)
            {
                var a = i < ours.Options.Count ? ours.Options[i] : null;
                var b = i < theirs.Options.Count ? theirs.Options[i] : null;
                if (a is null || b is null || Normalize(a) != Normalize(b))
                    result.Add(new CatalogDifference(ours.Id, $"Antwort {i + 1}", a, b));
            }
            if ((ours.ImageCredit ?? "") != (theirs.Caption ?? ""))
                result.Add(new CatalogDifference(ours.Id, "Bildnachweis", ours.ImageCredit, theirs.Caption));
        }
        result.AddRange(byId.Values.Select(q => new CatalogDifference(q.Id, "neu", null, q.Question)));
        return result;
    }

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
