using GesetzPortal.Ai.Consultation;
using GesetzPortal.Core.Laws;

namespace GesetzPortal.Tests.Consultation;

public class ConsultationPromptTests
{
    [Theory]
    [InlineData("STATUS: ANSWER\nDer Vermieter …", ConsultationStatus.Answer, "Der Vermieter …")]
    [InlineData("**STATUS: NO_BASIS**\nНа основании норм ответить нельзя.", ConsultationStatus.NoBasis, "На основании норм ответить нельзя.")]
    [InlineData("  status: off_topic \nI cannot answer.", ConsultationStatus.OffTopic, "I cannot answer.")]
    [InlineData("Der Vermieter kann kündigen …", ConsultationStatus.Unknown, "Der Vermieter kann kündigen …")]
    public void Parses_status_line(string reply, ConsultationStatus status, string text)
    {
        var parsed = ConsultationPrompt.ParseReply(reply);
        Assert.Equal(status, parsed.Status);
        Assert.Equal(text, parsed.Text);
    }

    [Fact]
    public void User_message_contains_numbered_norms_and_question()
    {
        var norms = new List<ContextNorm>
        {
            new(1, "bgb", "573", "§ 573 BGB", "Ordentliche Kündigung des Vermieters", "Bürgerliches Gesetzbuch", "(1) Der Vermieter kann …"),
        };
        var user = ConsultationPrompt.BuildUser("Можно ли выселить?", norms);
        Assert.Contains("[1] § 573 BGB – Ordentliche Kündigung des Vermieters (Bürgerliches Gesetzbuch)", user);
        Assert.Contains("<question>\nМожно ли выселить?\n</question>", user.ReplaceLineEndings("\n"));
    }
}

public class CitationCheckerTests
{
    private static readonly List<ContextNorm> Context =
    [
        new(10, "bgb", "573", "§ 573 BGB", null, "Bürgerliches Gesetzbuch", ""),
        new(11, "bgb", "573c", "§ 573c BGB", null, "Bürgerliches Gesetzbuch", ""),
    ];

    // Подставной справочник: в BGB есть 573, 573c и 574
    private static (string, string, int)? Resolve(string abbreviation, NormKind kind, string number) =>
        abbreviation == "BGB" && kind == NormKind.Section
            ? number switch { "573" => ("bgb", "573", 10), "573c" => ("bgb", "573c", 11), "574" => ("bgb", "574", 12), _ => null }
            : null;

    [Fact]
    public void Checks_existence_and_context_of_each_citation()
    {
        var answer = "Nach § 573 Abs. 2 BGB … die Frist (§ 573c BGB). Siehe auch § 574 BGB und § 999 BGB sowie § 5.";
        var c = CitationChecker.Check(answer, Context, Resolve);

        Assert.Contains(c, x => x.Text == "§ 573 BGB" && x.Exists && x.InContext);
        Assert.Contains(c, x => x.Text == "§ 573c BGB" && x.Exists && x.InContext);
        Assert.Contains(c, x => x.Text == "§ 574 BGB" && x.Exists && !x.InContext);   // есть, но не показывалась
        Assert.Contains(c, x => x.Text == "§ 999 BGB" && !x.Exists);                  // выдуманная
        Assert.Contains(c, x => x.Text == "§ 5" && x.Unclear);                        // без закона
    }

    [Fact]
    public void Same_citation_is_counted_once() =>
        Assert.Single(CitationChecker.Check("§ 573 BGB … § 573 BGB … § 573 Abs. 1 BGB", Context, Resolve));
}
