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
    // Служебная заметка модели перед статусом (Opus, вопрос владельца own-15) — отбрасывается
    [InlineData("Question about Ukrainian court — other country → OFF_TOPIC.\n\nSTATUS: OFF_TOPIC\nВаш вопрос касается Украины.",
        ConsultationStatus.OffTopic, "Ваш вопрос касается Украины.")]
    public void Parses_status_line(string reply, ConsultationStatus status, string text)
    {
        var parsed = ConsultationPrompt.ParseReply(reply);
        Assert.Equal(status, parsed.Status);
        Assert.Equal(text, parsed.Text);
    }

    [Fact]
    public void Status_far_from_start_is_not_a_status_line()
    {
        var reply = new string('x', ConsultationPrompt.StatusSearchChars) + "\nSTATUS: ANSWER\nText";
        Assert.Equal(ConsultationStatus.Unknown, ConsultationPrompt.ParseReply(reply).Status);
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

    // Подставной справочник: в базе только BGB с §§ 573, 573c, 574, 575
    private static bool LawKnown(string abbreviation) => abbreviation == "BGB";

    private static (string, string, int)? Resolve(string abbreviation, NormKind kind, string number) =>
        abbreviation == "BGB" && kind == NormKind.Section
            ? number switch
            {
                "573" => ("bgb", "573", 10), "573c" => ("bgb", "573c", 11),
                "574" => ("bgb", "574", 12), "575" => ("bgb", "575", 13), _ => null,
            }
            : null;

    // Текст показанных норм ссылается на § 575 BGB
    private static readonly HashSet<int> Mentioned = [13];

    [Fact]
    public void Sorts_citations_by_how_they_relate_to_the_shown_norms()
    {
        var answer = "Nach § 573 Abs. 2 BGB … die Frist (§ 573c BGB). Siehe auch § 574 BGB, § 575 BGB, § 999 BGB, § 9a OZG sowie § 5.";
        var c = CitationChecker.Check(answer, Context, LawKnown, Resolve, Mentioned);

        Assert.Equal(CitationKind.Shown, c.Single(x => x.Text == "§ 573 BGB").Kind);
        Assert.Equal(CitationKind.Shown, c.Single(x => x.Text == "§ 573c BGB").Kind);
        Assert.Equal(CitationKind.Outside, c.Single(x => x.Text == "§ 574 BGB").Kind);           // нарушение правила
        Assert.Equal(CitationKind.MentionedInShown, c.Single(x => x.Text == "§ 575 BGB").Kind); // из текста показанной нормы
        Assert.Equal(CitationKind.Invented, c.Single(x => x.Text == "§ 999 BGB").Kind);         // закон есть, нормы нет
        Assert.Equal(CitationKind.LawNotLoaded, c.Single(x => x.Text == "§ 9a OZG").Kind);      // закона нет в базе
        Assert.Equal(CitationKind.NoLaw, c.Single(x => x.Text == "§ 5").Kind);
    }

    [Fact]
    public void Same_citation_is_counted_once() =>
        Assert.Single(CitationChecker.Check("§ 573 BGB … § 573 BGB … § 573 Abs. 1 BGB", Context, LawKnown, Resolve, Mentioned));
}
