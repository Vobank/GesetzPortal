using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using GesetzPortal.Infrastructure.Gii;

namespace GesetzPortal.Infrastructure.EurLex;

/// <summary>Одна правка исправления: где («Seite 6, Artikel 5 Absatz 3»), что было («Anstatt») и как должно быть.</summary>
public sealed record CorrigendumItem(string Location, string Old, string New);

public enum CorrigendumOutcome
{
    /// <summary>Применено: текст и оформление.</summary>
    Applied,
    /// <summary>Применено, но правка шла через границу абзацев или пунктов списка — абзац показан без списка.</summary>
    AppliedPlain,
    /// <summary>Касается того, чего у нас нет: соображения (Erwägungsgründe), приложения, сноски.</summary>
    NotLoaded,
    /// <summary>Старый текст не найден — нужно посмотреть человеку.</summary>
    NotFound,
}

public sealed record CorrigendumResult(CorrigendumItem Item, CorrigendumOutcome Outcome, string? Article = null);

/// <summary>
/// Исправления актов ЕС (Berichtigung, D45b): разбор документа «Seite N, Artikel X Absatz Y: Anstatt: „…“ muss es heißen: „…“»
/// и применение к разобранному акту. Нужны для исправлений, которые ещё не вошли в сводную редакцию Бюро публикаций.
/// </summary>
public static partial class EurLexCorrigendum
{
    private static readonly XNamespace X = "http://www.w3.org/1999/xhtml";

    public static IReadOnlyList<CorrigendumItem> Parse(Stream xhtml)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        using var reader = XmlReader.Create(xhtml, settings);
        var body = XDocument.Load(reader).Root!.Element(X + "body")!;
        // Разметка исправлений разная (абзацы, ячейки таблиц, span в ячейке): строка — текст между границами блоков
        var text = new StringBuilder();
        void Walk(XNode node)
        {
            if (node is XText t) { text.Append(t.Value); return; }
            if (node is not XElement e) return;
            var block = e.Name.LocalName is "p" or "td" or "tr" or "div" or "li" or "br" or "table" or "hr";
            if (block) text.Append('\n');
            foreach (var c in e.Nodes()) Walk(c);
            if (block) text.Append('\n');
        }
        Walk(body);
        var lines = text.ToString().Split('\n').Select(Collapse).Where(l => l.Length > 0).ToList();
        return Parse(lines);
    }

    /// <summary>Правки из строк документа (по одной строке на абзац).</summary>
    public static IReadOnlyList<CorrigendumItem> Parse(IReadOnlyList<string> lines)
    {
        var result = new List<CorrigendumItem>();
        string? location = null;
        List<string>? old = null, current = null;
        List<string>? @new = null;
        void Flush()
        {
            if (location is not null && old is { Count: > 0 } && @new is { Count: > 0 })
                result.Add(new CorrigendumItem(location, Unquote(string.Join(" ", old)), Unquote(string.Join(" ", @new))));
            old = @new = current = null;
        }
        foreach (var line in lines)
        {
            if (LocationRegex().Match(line) is { Success: true } loc)
            {
                Flush();
                location = loc.Groups[1].Value.TrimEnd(':', ' ');
                continue;
            }
            if (line.StartsWith("Anstatt", StringComparison.Ordinal)) { old = []; current = old; AddRest(line, "Anstatt"); continue; }
            if (line.StartsWith("muss es heißen", StringComparison.Ordinal)) { @new = []; current = @new; AddRest(line, "muss es heißen"); continue; }
            if (line.StartsWith("ELI:", StringComparison.Ordinal) || line.StartsWith("ISSN", StringComparison.Ordinal)) { Flush(); location = null; continue; }
            if (NumberingRegex().IsMatch(line)) continue;   // «1.», «2.» — нумерация правок
            current?.Add(line);
        }
        Flush();
        return result;

        void AddRest(string line, string keyword)
        {
            var rest = line[keyword.Length..].TrimStart(':', ' ');
            if (rest.Length > 0) current!.Add(rest);
        }
    }

    /// <summary>Применить правки к акту: только к статьям (соображения и приложения не загружаются).</summary>
    public static (GiiLaw Law, IReadOnlyList<CorrigendumResult> Results) Apply(GiiLaw law, IReadOnlyList<CorrigendumItem> items)
    {
        var norms = law.Norms.ToList();
        var title = law.Title;
        var results = new List<CorrigendumResult>();
        foreach (var item in items)
        {
            if (item.Location.Contains("Erwägungsgrund", StringComparison.Ordinal) || item.Location.Contains("Anhang", StringComparison.Ordinal)
                || item.Location.Contains("Fußnote", StringComparison.Ordinal))
            {
                results.Add(new(item, CorrigendumOutcome.NotLoaded));
                continue;
            }
            if (ArticleRegex().Match(item.Location) is not { Success: true } am)
            {
                // «Seite 1, Titel» — название акта
                if (item.Location.Contains("Titel", StringComparison.Ordinal) && Collapse(title).Contains(StripActName(item.Old), StringComparison.Ordinal))
                {
                    title = Collapse(title).Replace(StripActName(item.Old), StripActName(item.New), StringComparison.Ordinal);
                    results.Add(new(item, CorrigendumOutcome.Applied));
                }
                else results.Add(new(item, CorrigendumOutcome.NotFound));
                continue;
            }
            var number = am.Groups[1].Value;
            var index = norms.FindIndex(n => n.Number == number);
            if (index < 0) { results.Add(new(item, CorrigendumOutcome.NotFound, number)); continue; }
            var (norm, outcome) = ApplyToNorm(norms[index], item);
            norms[index] = norm;
            results.Add(new(item, outcome, number));
        }
        return (law with { Title = title, Norms = norms }, results);
    }

    private static (GiiNorm Norm, CorrigendumOutcome Outcome) ApplyToNorm(GiiNorm norm, CorrigendumItem item)
    {
        var old = Collapse(item.Old);
        var @new = Collapse(item.New);
        var subsections = norm.Subsections.ToList();
        // В одном абзаце: текст, затем оформление (HTML без разрывов тегов в изменяемом месте)
        for (var i = 0; i < subsections.Count; i++)
        {
            var s = subsections[i];
            var text = Collapse(s.Text);
            foreach (var (o, n) in Variants(old, @new))
            {
                if (!text.Contains(o, StringComparison.Ordinal)) continue;
                var newText = text.Replace(o, n, StringComparison.Ordinal);
                var html = Collapse(s.Html);
                var escapedOld = Escape(o);
                if (html.Contains(escapedOld, StringComparison.Ordinal))
                {
                    subsections[i] = new GiiSubsection(s.Number, newText, html.Replace(escapedOld, Escape(n), StringComparison.Ordinal), ReferenceExtractor.Extract(newText));
                    return (norm with { Subsections = subsections }, CorrigendumOutcome.Applied);
                }
                subsections[i] = new GiiSubsection(s.Number, newText, $"<p>{Escape(newText)}</p>", ReferenceExtractor.Extract(newText));
                return (norm with { Subsections = subsections }, CorrigendumOutcome.AppliedPlain);
            }
        }
        // Через несколько абзацев статьи (например, правка всего абзаца с подпунктами) — заменить подряд идущие абзацы
        var joined = string.Join(" ", subsections.Select(s => Collapse(s.Text)));
        if (joined.Contains(old, StringComparison.Ordinal))
        {
            var newText = joined.Replace(old, @new, StringComparison.Ordinal);
            subsections = [new GiiSubsection(null, newText, $"<p>{Escape(newText)}</p>", ReferenceExtractor.Extract(newText))];
            return (norm with { Subsections = subsections }, CorrigendumOutcome.AppliedPlain);
        }
        return (norm, CorrigendumOutcome.NotFound);
    }

    /// <summary>Правка может включать метку пункта («8. ‚Antragsteller‘ …», «a) …») — пробуем с ней и без неё.</summary>
    private static IEnumerable<(string Old, string New)> Variants(string old, string @new)
    {
        yield return (old, @new);
        var lo = LabelRegex().Match(old);
        var ln = LabelRegex().Match(@new);
        if (lo.Success && ln.Success) yield return (old[lo.Length..], @new[ln.Length..]);
    }

    private static string StripActName(string s) => Collapse(s);

    private static string Unquote(string s)
    {
        s = Collapse(s);
        if (s.EndsWith("“.", StringComparison.Ordinal)) s = s[..^1];
        if (s.StartsWith('„')) s = s[1..];
        if (s.EndsWith('“')) s = s[..^1];
        return s.Trim();
    }

    private static string Collapse(string s) => SpacesRegex().Replace(s.Replace(' ', ' '), " ").Trim();

    private static string Escape(string s) =>
        s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    [GeneratedRegex(@"^(Seite \d+.*?)$")]
    private static partial Regex LocationRegex();

    [GeneratedRegex(@"Artikel (\d+[a-z]?)")]
    private static partial Regex ArticleRegex();

    [GeneratedRegex(@"^\d+\.$")]
    private static partial Regex NumberingRegex();

    [GeneratedRegex(@"^(?:\d+[a-z]?\.|[a-z]{1,2}\)|\(\d+[a-z]?\)) ")]
    private static partial Regex LabelRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpacesRegex();
}
