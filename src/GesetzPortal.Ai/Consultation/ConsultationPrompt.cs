using System.Text;
using System.Text.RegularExpressions;
using GesetzPortal.Infrastructure.Glossary;

namespace GesetzPortal.Ai.Consultation;

/// <summary>Норма, показанная модели: найдена поиском, текст действующей редакции.</summary>
public sealed record ContextNorm(int NormId, string LawSlug, string Segment, string Citation, string? Title, string LawTitle, string Text);

/// <summary>Слово вопроса из словаря синонимов (Q14): как его называет закон.</summary>
public sealed record ContextTerm(string Word, string LegalTerm, string? Note);

public enum ConsultationStatus
{
    /// <summary>Модель не начала ответ строкой STATUS.</summary>
    Unknown,
    /// <summary>Нормы отвечают на вопрос (полностью или частично).</summary>
    Answer,
    /// <summary>Вопрос о праве Германии, но в найденных нормах ответа нет.</summary>
    NoBasis,
    /// <summary>Вопрос не о федеральном праве Германии.</summary>
    OffTopic,
}

/// <summary>
/// Инструкции консультации (решение D2: только по найденным нормам, ссылка на каждую,
/// отказ без оснований; D3: информация, не Rechtsberatung; D6: ответ на языке вопроса,
/// немецкие термины в скобках). Одинаковы для всех моделей.
/// </summary>
public static partial class ConsultationPrompt
{
    public const string System = """
        You are the consultation assistant of GesetzPortal, a website with the official texts of German federal law.
        You answer questions about German federal law ONLY on the basis of the provisions given in <norms>.

        Rules:
        1. Use only the provisions in <norms>. Do not use other knowledge about laws, court decisions or legal practice.
           If the provisions do not answer the question, say so. Never guess and never invent provisions.
        2. Every legal statement must cite the provision it is based on, in German citation format with the law's
           abbreviation, for example "§ 573 Abs. 2 BGB", "Art. 16a GG", "§ 7 SGB II". Cite only provisions that appear in <norms>.
        3. Answer in the language of the question. For legal terms, add the German original in parentheses the first time,
           for example "расторжение (Kündigung)". When you quote the law, quote the German original. Apart from German
           terms and quotations, do not mix in words from other languages. If <glossary> gives a translation for a German
           term, use exactly that translation.
        4. This is legal information, not legal advice (Rechtsberatung). Explain what the provisions say; do not decide
           the user's individual case. Do not add a disclaimer, the website shows one.
           Write impersonally, like a reference work: never "I", "me", "my" or "we" in any language (not «Я понял»,
           «я считаю», «я не могу ответить», «Ich habe verstanden»). For example «Вопрос понят так: …»,
           «На основании этих норм ответить нельзя», «Nach diesen Vorschriften lässt sich das nicht beantworten».
        5. The first line of your reply must be exactly one of the following; write nothing before it, not even a note to yourself:
           STATUS: ANSWER     (the provisions answer the question, fully or partly)
           STATUS: NO_BASIS   (the question is about German law, but the provisions in <norms> do not answer it)
           STATUS: OFF_TOPIC  (the question is not about German federal law: other countries, everyday topics and so on)
           For NO_BASIS and OFF_TOPIC write after the status line one or two sentences in the language of the question
           saying that you cannot answer on the basis of the available provisions, and cite nothing (plus, if needed,
           the sentence from rule 7).
        6. For ANSWER: first a short answer (one to three sentences), then the reasoning with citations, then a last line
           "Normen:" with the cited provisions. At most about 350 words.
        7. People write the way they speak, often with typos. If the question is unclear, misspelled or can be read in
           different ways, begin (right after the status line) with a line "UNDERSTOOD: " and one impersonal sentence saying
           how the question is understood, for example
           "UNDERSTOOD: Вопрос понят так: арендодатель хочет расторгнуть договор, чтобы поселить в квартире своего друга."
           (in German "Die Frage wurde so verstanden: …", in English "The question is understood as: …").
           If the question can mean several things and the provisions cover only one of them, answer that one and say
           in one sentence what the person should clarify. Do not add such a sentence when the question is clear.
        8. If the provisions in <norms> set a deadline that matters for the question (for an objection, an appeal, a notice
           of termination, an application and so on), write right after the short answer one line "FRIST: " with the
           deadline and the provision, in the language of the question, for example
           "FRIST: Возражение (Widerspruch) — в течение одного месяца (§ 70 Abs. 1 VwGO)."
           Only a deadline that the provisions state; otherwise no such line.
        """;

    /// <summary>
    /// Второй заход (C15, решение владельца 08.11.2026): правило 9 для черновика — модель называет нормы, которых нет среди
    /// показанных и которые нужны для полного ответа (соседние нормы, постановления). Код достаёт их текст из базы
    /// (несуществующие выбрасывает), и ответ пишется заново с ними.
    /// </summary>
    public const string CheckRule = """
        9. Only if your answer would be wrong or misleading without a provision that is NOT in <norms> — because a condition,
           threshold, exception or deadline that decides the person's question is probably in that provision (for example
           the size threshold of a law in a neighbouring section, or an ordinance) — add one last line "CHECK: " with at
           most 3 such provisions in citation format, separated by semicolons, for example "CHECK: § 23 KSchG". The website
           will look them up and give you their text. Do NOT ask for provisions for completeness, background, related
           procedures or further rights; most questions need no CHECK line. If in doubt, write no CHECK line.
        """;

    /// <summary>Инструкции черновика: обычные + правило 9 (CHECK).</summary>
    public static string SystemWithCheck => System.TrimEnd() + "\n" + CheckRule;

    /// <summary>Строка «CHECK: …» из ответа: текст без неё и названные нормы (каждая — как написала модель).</summary>
    public static (string Text, IReadOnlyList<string> Requested) SplitCheck(string reply)
    {
        var requested = new List<string>();
        var text = CheckLineRegex().Replace(reply, m =>
        {
            requested.AddRange(m.Groups["list"].Value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            return "";
        });
        return (text.TrimEnd(), requested);
    }

    /// <summary>Нормы второго захода — в конец &lt;norms&gt; того же запроса (термины и глоссарий не меняются).</summary>
    public static string AppendNorms(string user, int shownCount, IReadOnlyList<ContextNorm> added)
    {
        var i = user.IndexOf("</norms>", StringComparison.Ordinal);
        if (i < 0 || added.Count == 0) return user;
        var sb = new StringBuilder();
        for (var k = 0; k < added.Count; k++)
        {
            var n = added[k];
            var title = n.Title is null ? "" : $" – {n.Title}";
            sb.AppendLine($"[{shownCount + k + 1}] {n.Citation}{title} ({n.LawTitle}) — added on request (CHECK)");
            sb.AppendLine(n.Text.Trim());
            sb.AppendLine();
        }
        return user[..i] + sb + user[i..];
    }

    public static string BuildUser(string question, IReadOnlyList<ContextNorm> norms, IReadOnlyList<ContextTerm>? terms = null,
        IReadOnlyList<SelectedTerm>? glossary = null, IReadOnlyList<(string Question, string Answer)>? earlier = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<norms>");
        for (var i = 0; i < norms.Count; i++)
        {
            var n = norms[i];
            var title = n.Title is null ? "" : $" – {n.Title}";
            sb.AppendLine($"[{i + 1}] {n.Citation}{title} ({n.LawTitle})");
            sb.AppendLine(n.Text.Trim());
            sb.AppendLine();
        }
        sb.AppendLine("</norms>");
        sb.AppendLine();
        if (terms is { Count: > 0 })
        {
            // Только когда в вопросе есть слово словаря: остальные запросы не меняются
            sb.AppendLine("<terms>");
            sb.AppendLine("Words in the question that the law names differently (website glossary, not a legal provision; do not cite it):");
            foreach (var t in terms)
                sb.AppendLine($"- \"{t.Word}\" → {t.LegalTerm}{(t.Note is null ? "" : $". {t.Note}")}");
            sb.AppendLine("</terms>");
            sb.AppendLine();
        }
        if (glossary is { Count: > 0 })
        {
            // Переводы терминов на язык вопроса — только когда вопрос не на немецком (D7, Q16)
            sb.AppendLine("<glossary>");
            sb.AppendLine("Translations of German legal terms into the language of the question (website glossary, not a legal provision; do not cite it):");
            foreach (var g in glossary)
                sb.AppendLine($"- {g.Term} → {g.Translation}{(g.Note is null ? "" : $" ({g.Note})")}");
            sb.AppendLine("</glossary>");
            sb.AppendLine();
        }
        if (earlier is { Count: > 0 })
        {
            // Уточнение в «деле» (Q28): только чтобы понять вопрос; это не нормы и не источник ссылок
            sb.AppendLine("<case>");
            sb.AppendLine("The question below is a follow-up in the same case. Earlier in this case (for understanding only; it is not a legal provision, do not cite from it, cite only <norms>):");
            for (var i = 0; i < earlier.Count; i++)
            {
                sb.AppendLine($"Question {i + 1}: {earlier[i].Question.Trim()}");
                sb.AppendLine($"Short answer {i + 1}: {earlier[i].Answer.Trim()}");
            }
            sb.AppendLine("</case>");
            sb.AppendLine();
        }
        sb.AppendLine("<question>");
        sb.AppendLine(question.Trim());
        sb.AppendLine("</question>");
        return sb.ToString();
    }

    /// <summary>
    /// Статус из строки «STATUS: …» и текст после неё. Обычно это первая строка; если модель написала что-то
    /// перед ней (служебную заметку вроде «Question about Ukrainian court → OFF_TOPIC.»), это отбрасывается:
    /// посетитель видит только ответ. Строка статуса ищется в начале ответа (первые <see cref="StatusSearchChars"/> знаков).
    /// </summary>
    public static (ConsultationStatus Status, string Text) ParseReply(string reply)
    {
        var text = reply.Trim();
        var m = StatusLineRegex().Match(text[..Math.Min(text.Length, StatusSearchChars)]);
        if (!m.Success) return (ConsultationStatus.Unknown, text);

        var status = m.Groups["s"].Value.ToUpperInvariant() switch
        {
            "ANSWER" => ConsultationStatus.Answer,
            "NO_BASIS" => ConsultationStatus.NoBasis,
            "OFF_TOPIC" => ConsultationStatus.OffTopic,
            _ => ConsultationStatus.Unknown,
        };
        return (status, text[(m.Index + m.Length)..].Trim());
    }

    /// <summary>Где искать строку статуса: служебная заметка перед ней — одна-две фразы.</summary>
    public const int StatusSearchChars = 600;

    // «CHECK: § 23 KSchG; § 1 BABRiGeschwV» — строка в любом месте ответа, возможно в ** **
    [GeneratedRegex(@"^[ \t*`_#>]*CHECK\s*:\s*[*`_]*(?<list>[^\r\n]*)\r?\n?", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex CheckLineRegex();

    // Строка статуса может быть в ** ** или ` ` — модели любят оформление; начало строки, не обязательно первой
    [GeneratedRegex(@"^[ \t*`_#>]*STATUS\s*:\s*(?<s>ANSWER|NO_BASIS|OFF_TOPIC)\b[*`_]*[^\n]*", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex StatusLineRegex();
}
