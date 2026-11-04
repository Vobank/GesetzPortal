using GesetzPortal.Core.Learning;

namespace GesetzPortal.Infrastructure.Learning;

/// <summary>Ответ в пробном экзамене: вопрос, выбранный вариант (null — без ответа), верно ли.</summary>
public sealed record ExamAnswer(TestQuestion Question, int? Chosen)
{
    public bool IsCorrect => Chosen is { } c && c == Question.Answer;
}

/// <summary>Итог пробного экзамена; сдан — не меньше 17 верных из 33 (§ 1 Abs. 3 EinbTestV).</summary>
public sealed record ExamResult(IReadOnlyList<ExamAnswer> Answers)
{
    public int Correct => Answers.Count(a => a.IsCorrect);
    public bool Passed => Correct >= TestExamRules.PassMark;
}

/// <summary>
/// Пробный экзамен «как настоящий» (E7): 30 общих вопросов и 3 вопроса выбранной земли (§ 1 Abs. 2 EinbTestV), случайно —
/// настоящие 100 листов не публикуются. Лист передаётся в адресе (идентификаторы вопросов), ответы — параметрами формы;
/// на сервере ничего не хранится.
/// </summary>
public static class TestExam
{
    public static IReadOnlyList<TestQuestion> Create(IReadOnlyList<TestQuestion> catalog, string stateCode, Random random)
    {
        var state = EinbuergerungstestCatalog.States.Single(s => s.Code == stateCode).Name;
        var general = catalog.Where(q => !q.IsStateQuestion).ToArray();
        var local = catalog.Where(q => q.State == state).ToArray();
        random.Shuffle(general);
        random.Shuffle(local);
        return
        [
            .. general.Take(TestExamRules.Questions - TestExamRules.StateQuestions).OrderBy(q => q.Number),
            .. local.Take(TestExamRules.StateQuestions).OrderBy(q => q.Number),
        ];
    }

    /// <summary>Лист из адреса: «I-001.I-017.…» → вопросы; null — лист испорчен (не 33 вопроса, повтор, чужая земля).</summary>
    public static IReadOnlyList<TestQuestion>? Parse(IReadOnlyDictionary<string, TestQuestion> byId, string? sheet)
    {
        var ids = (sheet ?? "").Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (ids.Length != TestExamRules.Questions || ids.Distinct().Count() != ids.Length) return null;
        var questions = ids.Select(id => byId.GetValueOrDefault(id)).ToList();
        if (questions.Any(q => q is null)) return null;
        var states = questions.Where(q => q!.IsStateQuestion).Select(q => q!.State).Distinct().ToList();
        if (questions.Count(q => q!.IsStateQuestion) != TestExamRules.StateQuestions || states.Count != 1) return null;
        return questions!;
    }

    public static string Sheet(IEnumerable<TestQuestion> questions) => string.Join('.', questions.Select(q => q.Id));

    public static ExamResult Evaluate(IReadOnlyList<TestQuestion> sheet, IReadOnlyList<int?> chosen) =>
        new([.. sheet.Select((q, i) => new ExamAnswer(q, i < chosen.Count && chosen[i] is >= 0 and < TestExamRules.Options ? chosen[i] : null))]);
}
