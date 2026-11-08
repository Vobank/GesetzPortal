using System.Text.RegularExpressions;

namespace GesetzPortal.Ai.Consultation;

/// <summary>
/// Ответ консультации, разобранный для страницы-справки (решение D4): как понят вопрос, вывод, срок, обоснование.
/// Строка модели «Normen:» отбрасывается — нормы показываются сбоку.
/// </summary>
/// <param name="Understood">«Вопрос понят так: …» (правило 7 инструкций, C8; безлично — замечание 09.11.2026); null — вопрос ясен.</param>
/// <param name="Result">Вывод — первый абзац после служебных строк.</param>
/// <param name="Frist">Срок («FRIST:», правило 8): обжалование, расторжение, заявление …; null — срока нет.</param>
/// <param name="Reasoning">Обоснование — остальные абзацы.</param>
public sealed record AnswerSections(string? Understood, string Result, string? Frist, IReadOnlyList<string> Reasoning)
{
    /// <summary>Весь текст ответа, который показывается (для поиска ссылок).</summary>
    public IEnumerable<string> AllText => new[] { Understood, Result, Frist }.OfType<string>().Concat(Reasoning);
}

public static partial class AnswerParser
{
    /// <summary>Разбор текста после строки статуса (<see cref="ConsultationPrompt.ParseReply"/>).</summary>
    public static AnswerSections Split(string text)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n').ToList();
        string? understood = null, frist = null;
        var body = new List<string>();
        var inNormList = false;

        foreach (var raw in lines)
        {
            var line = raw.TrimEnd();
            var bare = StripMarkdown(line);

            if (MarkerRegex("UNDERSTOOD").Match(bare) is { Success: true } u) { understood ??= u.Groups["text"].Value.Trim(); continue; }
            if (MarkerRegex("FRIST").Match(bare) is { Success: true } f) { frist ??= f.Groups["text"].Value.Trim(); continue; }

            // Отдельная строка-заголовок «**Begründung**» / «**Обоснование:**» — у страницы свой заголовок «Обоснование»
            // (было два подряд; задание 08.11.2026)
            if (ReasoningHeadingRegex().IsMatch(bare.TrimEnd(':', ' '))) continue;

            // «Normen:» и перечень за ней — до конца ответа или до пустой строки
            if (NormenRegex().IsMatch(bare)) { inNormList = true; continue; }
            if (inNormList)
            {
                if (bare.Length == 0 || ListItemRegex().IsMatch(bare) || CitationOnlyRegex().IsMatch(bare)) continue;
                inNormList = false;
            }

            body.Add(line);
        }

        var paragraphs = Paragraphs(body);

        // Без метки: «Я понял ваш вопрос так: …» первой фразой (ответы, полученные до правила с меткой)
        if (understood is null && paragraphs.Count > 0 && UnderstoodPhraseRegex().IsMatch(StripMarkdown(paragraphs[0])))
        {
            var first = paragraphs[0];
            var end = SentenceEnd(first);
            understood = first[..end].Trim();
            var rest = first[end..].Trim();
            if (rest.Length > 0) paragraphs[0] = rest; else paragraphs.RemoveAt(0);
        }

        var result = paragraphs.Count > 0 ? paragraphs[0] : "";
        // Безлично, как справка (09.11.2026): старая формула «Я понял ваш вопрос так:» → «Вопрос понят так:»
        if (understood is not null) understood = AnswerStyle.ImpersonalUnderstood(understood);
        return new AnswerSections(understood, result, frist, paragraphs.Skip(1).ToList());
    }

    private static List<string> Paragraphs(List<string> lines)
    {
        var paragraphs = new List<string>();
        var current = new List<string>();
        foreach (var line in lines)
        {
            if (line.Trim().Length == 0)
            {
                if (current.Count > 0) paragraphs.Add(string.Join("\n", current).Trim());
                current.Clear();
            }
            else current.Add(line);
        }
        if (current.Count > 0) paragraphs.Add(string.Join("\n", current).Trim());
        return paragraphs.Where(p => p.Length > 0).ToList();
    }

    private static int SentenceEnd(string text)
    {
        var m = SentenceEndRegex().Match(text);
        return m.Success ? m.Index + m.Length : text.Length;
    }

    private static string StripMarkdown(string line) => line.Trim().Trim('*', '_', '#').Trim();

    private static Regex MarkerRegex(string name) => name == "FRIST" ? FristRegex() : UnderstoodRegex();

    [GeneratedRegex(@"^\**\s*UNDERSTOOD\s*\**\s*:\s*\**(?<text>.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex UnderstoodRegex();

    [GeneratedRegex(@"^\**\s*FRIST\s*\**\s*:\s*\**(?<text>.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex FristRegex();

    [GeneratedRegex(@"^(Begründung|Обоснование|Обґрунтування|Gerekçe|Reasoning|Justification|Uzasadnienie|Motivare|Obrazloženje|Motivazione|Fundamentación|Justificación|Fundamentação|Justificação)$", RegexOptions.IgnoreCase)]
    private static partial Regex ReasoningHeadingRegex();

    [GeneratedRegex(@"^\**\s*Normen\s*\**\s*:", RegexOptions.IgnoreCase)]
    private static partial Regex NormenRegex();

    [GeneratedRegex(@"^\s*(?:[-*•]|\d+[.)])\s+")]
    private static partial Regex ListItemRegex();

    // Строка, где только ссылки: «§ 536 BGB, § 535 BGB»
    [GeneratedRegex(@"^(?:\s*(?:§§?|Art\.)\s*[\w\s.,/-]+?)+$")]
    private static partial Regex CitationOnlyRegex();

    // «Я понял ваш вопрос так», «Ich habe Ihre Frage so verstanden», «I understood your question as» …
    [GeneratedRegex(@"^(?:Я понял|Я поняла|Я зрозумів|Я зрозуміла|Ich habe Ihre Frage|Ich verstehe Ihre Frage|I understood your question|I understand your question|Sorunuzu|Zrozumiałem|Zrozumiałam|Am înțeles|Ho capito|He entendido|Entendí|J['’]ai compris|Entendi|Razumio sam|Razumjela sam)", RegexOptions.IgnoreCase)]
    private static partial Regex UnderstoodPhraseRegex();

    [GeneratedRegex(@"[.!?](?=\s|$)")]
    private static partial Regex SentenceEndRegex();
}
