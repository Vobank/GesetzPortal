using GesetzPortal.Infrastructure.Reading;

namespace GesetzPortal.Tests.Reading;

/// <summary>
/// Номер абзаца «(1)» выносится из текста (D12: на компьютере — на левом поле, как в печатных комментариях).
/// Фрагменты — как ContentRenderer выдаёт § 573 BGB: абзац в &lt;p&gt; или в div.gp-p со списком.
/// </summary>
public class ParagraphNumberTests
{
    [Fact]
    public void Number_is_taken_from_the_start_of_a_paragraph()
    {
        var (number, html) = ParagraphNumber.Split("<p>(1) Der Vermieter kann nur k&#252;ndigen, wenn …</p>", "1");
        Assert.Equal("(1)", number);
        Assert.Equal("<p>Der Vermieter kann nur k&#252;ndigen, wenn …</p>", html);
    }

    [Fact]
    public void Number_is_taken_from_a_paragraph_with_a_list()
    {
        var (number, html) = ParagraphNumber.Split(
            "<div class=\"gp-p\">(2) Ein berechtigtes Interesse … liegt insbesondere vor, wenn <dl class=\"gp-list\"><dt>1.</dt><dd>…</dd></dl></div>", "2");
        Assert.Equal("(2)", number);
        Assert.StartsWith("<div class=\"gp-p\">Ein berechtigtes Interesse", html);
    }

    [Theory]
    [InlineData("<p>(1a) Text</p>", "1a", "(1a)", "<p>Text</p>")]
    [InlineData("<p> (2) (weggefallen)</p>", "2", "(2)", "<p>(weggefallen)</p>")]
    [InlineData("<p>Text ohne Nummer (1)</p>", "1", null, "<p>Text ohne Nummer (1)</p>")]   // номер не в начале — не трогаем
    [InlineData("<p>(2) Text</p>", "1", null, "<p>(2) Text</p>")]                           // другой номер — не трогаем
    [InlineData("<p>(1) Text</p>", null, null, "<p>(1) Text</p>")]                          // у абзаца нет номера
    [InlineData("<p class=\"gp-heading\">(1) Text</p>", "1", null, "<p class=\"gp-heading\">(1) Text</p>")] // заголовок — не абзац
    public void Only_the_own_number_at_the_very_start_is_taken(string source, string? subsection, string? expectedNumber, string expectedHtml)
    {
        var (number, html) = ParagraphNumber.Split(source, subsection);
        Assert.Equal(expectedNumber, number);
        Assert.Equal(expectedHtml, html);
    }

    [Fact]
    public void Link_at_the_start_of_the_text_stays()
    {
        var (number, html) = ParagraphNumber.Split("<p>(3) <a class=\"gp-ref\" href=\"/ru/gesetze/bgb/574\">§ 574</a> gilt.</p>", "3");
        Assert.Equal("(3)", number);
        Assert.Equal("<p><a class=\"gp-ref\" href=\"/ru/gesetze/bgb/574\">§ 574</a> gilt.</p>", html);
    }
}
