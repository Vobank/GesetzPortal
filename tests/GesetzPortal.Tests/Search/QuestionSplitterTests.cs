using GesetzPortal.Infrastructure.Search;

namespace GesetzPortal.Tests.Search;

/// <summary>Без модели: без приветствий и по частям (замер «потолка», вариант «в», 07.11.2026).</summary>
public class QuestionSplitterTests
{
    [Fact]
    public void Greeting_and_help_request_are_removed()
    {
        var parts = QuestionSplitter.Split("Привет! Помоги пожалуйста с моим вопросом. Хозяин квартиры поднял квартплату на 20 процентов, это законно?");
        Assert.NotNull(parts);
        Assert.DoesNotContain(parts!, p => p.Contains("Привет") || p.Contains("Помоги"));
        Assert.Contains(parts!, p => p.Contains("Хозяин квартиры поднял квартплату"));
    }

    [Fact]
    public void Long_question_is_split_into_sentences()
    {
        var parts = QuestionSplitter.Split("Меня уволили без предупреждения после пяти лет работы. Работодатель не заплатил последнюю зарплату. Что мне делать и куда обращаться?");
        Assert.Equal(3, parts!.Count);
    }

    [Fact]
    public void Short_plain_question_is_not_split() =>
        Assert.Null(QuestionSplitter.Split("Сколько дней отпуска положено по закону?"));

    [Fact]
    public void German_greeting_is_removed() =>
        Assert.Equal("Was darf die Polizei bei einer Kontrolle", QuestionSplitter.Clean("Hallo, schau mal: Was darf die Polizei bei einer Kontrolle? Kannst du mir bitte helfen?").Split('?')[0].Trim());

    [Fact]
    public void Off_on_the_site() => Assert.False(new SearchOptions().SplitQuestion);
}
