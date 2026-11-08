using GesetzPortal.Ai.Consultation;

namespace GesetzPortal.Tests.Consultation;

/// <summary>Стиль ответа — безлично, как справка (замечание владельца 09.11.2026).</summary>
public class AnswerStyleTests
{
    [Theory]
    [InlineData("Я понял ваш вопрос так: арендодатель хочет расторгнуть договор.", "Вопрос понят так: арендодатель хочет расторгнуть договор.")]
    [InlineData("Я поняла вопрос так: речь о Jobcenter.", "Вопрос понят так: речь о Jobcenter.")]
    [InlineData("Ich habe Ihre Frage so verstanden: Der Vermieter will kündigen.", "Die Frage wurde so verstanden: Der Vermieter will kündigen.")]
    [InlineData("I understood your question as: the landlord wants to terminate.", "The question is understood as: the landlord wants to terminate.")]
    [InlineData("Вопрос понят так: уже безлично.", "Вопрос понят так: уже безлично.")]
    public void Understood_line_becomes_impersonal(string text, string expected) =>
        Assert.Equal(expected, AnswerStyle.ImpersonalUnderstood(text));

    [Theory]
    [InlineData("Да, арендную плату можно снизить (§ 536 Abs. 1 BGB).", "")]
    [InlineData("Ja, der Vermieter darf kündigen (§ 573 BGB). Die EU-Verordnung gilt nicht.", "")]                    // «Ja», «EU» — не «я»
    [InlineData("Neugefasst durch Bek. v. 2.1.2002 I 42, BGBl. I S. 3022; SGB I gilt.", "")]                           // римская I
    [InlineData("Я считаю, что срок пропущен.", "Я")]
    [InlineData("По моему мнению, мне кажется, ответ — нет.", "мне")]
    [InlineData("Ich kann das nicht beantworten.", "Ich")]
    [InlineData("I cannot answer this based on the provisions.", "I")]
    public void First_person_words_are_found(string text, string expected) =>
        Assert.Equal(expected, string.Join(",", AnswerStyle.FirstPerson(text)));

    [Fact]
    public void Parser_turns_old_understood_formula_impersonal()
    {
        var s = AnswerParser.Split("UNDERSTOOD: Я понял ваш вопрос так: вас уволили.\nДа, можно подать иск (§ 4 KSchG).");
        Assert.Equal("Вопрос понят так: вас уволили.", s.Understood);
    }

    // Инструкция модели: безлично, пример правила 7 — «Вопрос понят так», нигде нет «Я понял»
    [Fact]
    public void Prompt_asks_for_impersonal_style()
    {
        Assert.Contains("Write impersonally, like a reference work", ConsultationPrompt.System);
        Assert.Contains("UNDERSTOOD: Вопрос понят так:", ConsultationPrompt.System);
        Assert.DoesNotContain("UNDERSTOOD: Я понял", ConsultationPrompt.System);
    }
}
