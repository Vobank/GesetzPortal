using GesetzPortal.Core.Learning;
using GesetzPortal.Infrastructure.Learning;

namespace GesetzPortal.Tests.Learning;

/// <summary>Темы и пробный экзамен (шаг 5, E7).</summary>
public class TestExamTests
{
    private static readonly EinbuergerungstestCatalogData Catalog = EinbuergerungstestCatalog.Load();

    [Fact]
    public void Every_question_has_a_known_topic_and_state_questions_are_land()
    {
        Assert.All(Catalog.Questions, q => Assert.True(q.Topic is { } t && TestTopics.IsKnown(t), q.Id));
        Assert.All(Catalog.Questions, q => Assert.Equal(q.IsStateQuestion, q.Topic == TestTopics.State));
        Assert.All(TestTopics.General, t => Assert.True(Catalog.InTopic(t).Count >= 5, t));
        Assert.Equal(300, TestTopics.General.Sum(t => Catalog.InTopic(t).Count));
        Assert.Equal(10, Catalog.InTopic(TestTopics.State, "BY").Count);
        Assert.Empty(Catalog.InTopic(TestTopics.State, "XX"));
    }

    [Fact]
    public void Exam_has_30_general_and_3_questions_of_the_chosen_state()
    {
        var exam = TestExam.Create(Catalog.Questions, "HE", new Random(7));
        Assert.Equal(TestExamRules.Questions, exam.Count);
        Assert.Equal(30, exam.Count(q => !q.IsStateQuestion));
        Assert.All(exam.Where(q => q.IsStateQuestion), q => Assert.Equal("Hessen", q.State));
        Assert.Equal(exam.Count, exam.Distinct().Count());
        Assert.NotEqual(TestExam.Sheet(exam), TestExam.Sheet(TestExam.Create(Catalog.Questions, "HE", new Random(8))));
    }

    [Fact]
    public void Sheet_round_trips_and_broken_sheets_are_rejected()
    {
        var exam = TestExam.Create(Catalog.Questions, "BE", new Random(1));
        Assert.Equal(exam, TestExam.Parse(Catalog.ById, TestExam.Sheet(exam)));
        Assert.Null(TestExam.Parse(Catalog.ById, null));
        Assert.Null(TestExam.Parse(Catalog.ById, TestExam.Sheet(exam.Skip(1))));                        // 32 вопроса
        Assert.Null(TestExam.Parse(Catalog.ById, TestExam.Sheet(exam.Skip(1).Append(exam[1]))));         // повтор
        Assert.Null(TestExam.Parse(Catalog.ById, TestExam.Sheet(exam.Take(32).Append(Catalog.ById["I-300"])))); // 2 о земле
        Assert.Null(TestExam.Parse(Catalog.ById, TestExam.Sheet(exam.Take(32).Append(Catalog.ById["BY-01"])))); // две земли
        Assert.Null(TestExam.Parse(Catalog.ById, TestExam.Sheet(exam.Take(32)) + ".I-999"));
    }

    [Fact]
    public void Passed_with_17_correct_answers()
    {
        var exam = TestExam.Create(Catalog.Questions, "SN", new Random(3));
        int? Right(TestQuestion q) => q.Answer;
        int? Wrong(TestQuestion q) => (q.Answer + 1) % 4;
        var seventeen = exam.Select((q, i) => i < 17 ? Right(q) : Wrong(q)).ToList();
        var sixteen = exam.Select((q, i) => i < 16 ? Right(q) : i == 16 ? null : Wrong(q)).ToList();
        Assert.True(TestExam.Evaluate(exam, seventeen).Passed);
        var failed = TestExam.Evaluate(exam, sixteen);
        Assert.Equal((16, false), (failed.Correct, failed.Passed));
        Assert.Null(failed.Answers[16].Chosen);
        Assert.Null(TestExam.Evaluate(exam, [7, -1]).Answers[0].Chosen);   // вне 0–3 — «без ответа»
    }
}
