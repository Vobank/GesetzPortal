using GesetzPortal.Ai.Consultation;
using GesetzPortal.Web.Consultation;

namespace GesetzPortal.Tests.Consultation;

/// <summary>Страница консультации (C11): разбор ответа на части справки.</summary>
public class AnswerParserTests
{
    [Fact]
    public void Splits_understood_result_deadline_reasoning_and_drops_normen_line()
    {
        var s = AnswerParser.Split("""
            UNDERSTOOD: Я понял ваш вопрос так: орган отказал вам, и вы хотите это обжаловать.
            Против отказа можно подать возражение (Widerspruch).
            FRIST: Возражение — в течение одного месяца (§ 70 Abs. 1 VwGO).

            Возражение подаётся в орган, который вынес решение (§ 70 Abs. 1 VwGO).

            Если возражение отклонено, можно подать иск (§ 74 VwGO).

            Normen: § 68 VwGO, § 70 VwGO, § 74 VwGO
            """);
        Assert.Equal("Вопрос понят так: орган отказал вам, и вы хотите это обжаловать.", s.Understood);   // безлично (09.11.2026)
        Assert.Equal("Против отказа можно подать возражение (Widerspruch).", s.Result);
        Assert.Equal("Возражение — в течение одного месяца (§ 70 Abs. 1 VwGO).", s.Frist);
        Assert.Equal(2, s.Reasoning.Count);
        Assert.DoesNotContain(s.AllText, t => t.Contains("Normen:"));
    }

    [Fact]
    public void Understood_phrase_without_marker_is_recognised()
    {
        var s = AnswerParser.Split("Я понял ваш вопрос так: кран сломался не по вашей вине. Да, арендную плату можно снизить (§ 536 Abs. 1 BGB).\n\nОбоснование …");
        Assert.Equal("Вопрос понят так: кран сломался не по вашей вине.", s.Understood);
        Assert.Equal("Да, арендную плату можно снизить (§ 536 Abs. 1 BGB).", s.Result);
        Assert.Null(s.Frist);
    }

    [Fact]
    public void Markdown_markers_and_bulleted_norm_list_are_handled()
    {
        var s = AnswerParser.Split("**FRIST:** zwei Wochen (§ 4 KSchG)\nKurz: ja.\n\n**Normen:**\n- § 1 KSchG\n- § 4 KSchG");
        Assert.Equal("zwei Wochen (§ 4 KSchG)", s.Frist);
        Assert.Equal("Kurz: ja.", s.Result);
        Assert.Empty(s.Reasoning);
    }

    [Theory]
    [InlineData("**Обоснование:**")]
    [InlineData("**Begründung**")]
    [InlineData("**Gerekçe:**")]
    [InlineData("Reasoning")]
    public void Model_reasoning_heading_is_dropped_the_page_has_its_own(string heading)
    {
        // Задание 08.11.2026: «Обоснование» дважды подряд — заголовок страницы и строка модели
        var s = AnswerParser.Split($"Ja.\n\n{heading}\n\n- **Grundsatz:** § 536 BGB.\n\n**Umfang**\n\nText.");
        Assert.Equal("Ja.", s.Result);
        Assert.Equal(["- **Grundsatz:** § 536 BGB.", "**Umfang**", "Text."], s.Reasoning);
    }

    [Fact]
    public void Clear_question_has_no_understood_block() =>
        Assert.Null(AnswerParser.Split("Ja.\n\nBegründung.").Understood);
}

public class AnswerHtmlTests
{
    private static AnswerHtml Html(params CheckedCitation[] citations) => new(citations, "ru", "nicht geprüft", "откроется в новой вкладке");

    /// <summary>Ссылка на норму в ответе — в новой вкладке, сразу на нужном абзаце (D13, раздел 8 задания по дизайну).</summary>
    [Fact]
    public void Shown_norm_opens_in_a_new_tab_at_the_paragraph()
    {
        var html = Html(new CheckedCitation("§ 536 BGB", "bgb", "536", CitationKind.Shown))
            .Line("Можно (§ 536 Abs. 1 BGB).");
        Assert.Contains("href=\"/ru/gesetze/bgb/536#abs-1\" target=\"_blank\" rel=\"noopener\"", html);
        Assert.Contains("class=\"new-tab\" viewBox", html);
        Assert.Contains("<span class=\"visually-hidden\"> (откроется в новой вкладке)</span></a>", html);
    }

    [Fact]
    public void Mentioned_norm_links_to_its_page_and_outside_norm_is_marked_not_linked()
    {
        var html = Html(
                new CheckedCitation("§ 535 BGB", "bgb", "535", CitationKind.MentionedInShown),
                new CheckedCitation("§ 543 BGB", "bgb", "543", CitationKind.Outside))
            .Line("См. § 535 BGB и § 543 BGB.");
        Assert.Contains("href=\"/ru/gesetze/bgb/535\" target=\"_blank\"", html);
        Assert.DoesNotContain("543\"", html);
        Assert.Contains("543 BGB <span class=\"answer-unchecked\">(nicht gepr&#252;ft)</span>", html);
    }

    [Fact]
    public void Model_text_is_escaped_and_only_bold_is_kept()
    {
        var html = Html().Line("<script>alert(1)</script> **важно**");
        Assert.DoesNotContain("<script>", html);
        Assert.Contains("<strong>", html);
    }

    [Fact]
    public void Bulleted_paragraph_becomes_a_list() =>
        Assert.StartsWith("<ul><li>", Html().Paragraph("- один\n- два"));

    [Theory]
    [InlineData("bgb", "536", "norm-bgb-536")]
    [InlineData("stvo", "Anlage 2", "norm-stvo-anlage-2")]
    public void Anchor(string law, string segment, string expected) =>
        Assert.Equal(expected, AnswerHtml.NormAnchor(law, segment));
}

public class QuestionRateLimiterTests
{
    private sealed class ManualTime : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 11, 2, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void Five_questions_per_ten_minutes_per_client()
    {
        var time = new ManualTime();
        var limiter = new QuestionRateLimiter(new QuestionPageOptions(), time);
        for (var i = 0; i < 5; i++) Assert.True(limiter.TryAcquire("1.2.3.4"));
        Assert.False(limiter.TryAcquire("1.2.3.4"));
        Assert.True(limiter.TryAcquire("5.6.7.8")); // другой адрес — свой счёт
        time.Now = time.Now.AddMinutes(10);
        Assert.True(limiter.TryAcquire("1.2.3.4"));
    }
}
