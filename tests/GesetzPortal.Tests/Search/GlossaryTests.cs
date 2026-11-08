using GesetzPortal.Ai.Consultation;
using GesetzPortal.Core.Localization;
using GesetzPortal.Infrastructure.Glossary;

namespace GesetzPortal.Tests.Search;

/// <summary>Юридический глоссарий (Q16): файл, выбор терминов для консультации, блок в запросе к модели.</summary>
public class GlossaryTests
{
    private static readonly IReadOnlyList<GlossaryFileEntry> File = TermGlossarySync.LoadEmbedded();

    private static readonly string[] Translated = [.. SupportedLanguages.All.Where(l => l != SupportedLanguages.German).Select(l => l.Code)];

    /// <summary>Пилот 01.11.2026 — первые 30 терминов, переводы на 11 языков; расширение 04.11.2026 — пока только русский.</summary>
    private const int PilotCount = 30;

    [Fact]
    public void Glossary_has_three_hundred_terms_without_repeats()
    {
        // 300 + «Rechtliche Betreuung» (решение владельца 08.11.2026: Betreuung, Vormundschaft и Pflegschaft не путать)
        Assert.Equal(301, File.Count);
        Assert.Equal(File.Count, File.Select(e => GlossarySync.Slugify(e.Term)).Distinct().Count());
    }

    [Fact]
    public void Every_term_has_definition_norm_format_and_russian_translation() =>
        Assert.All(File, e =>
        {
            Assert.False(string.IsNullOrWhiteSpace(e.Definition), e.Term);
            Assert.True(e.Translations.ContainsKey("ru"), e.Term);
            Assert.All(e.Translations.Keys, k => Assert.Contains(k, Translated));
            Assert.All(e.Translations.Values, t => Assert.False(string.IsNullOrWhiteSpace(t.Text), e.Term));
            if (e.Norm is not null) Assert.Matches(@"^[a-z0-9-]+/[0-9]+[a-z]*$", e.Norm);
        });

    [Fact]
    public void Pilot_terms_keep_all_eleven_translations() =>
        Assert.All(File.Take(PilotCount), e => Assert.Equal(Translated.Order(), e.Translations.Keys.Order()));

    [Fact]
    public void Expansion_covers_authority_letter_words() =>
        Assert.All(new[] { "Bescheid", "Widerspruch", "Frist", "Anhörung", "Bekanntgabe", "Zustellung", "Widerspruchsfrist" },
            w => Assert.Contains(File, e => e.Term == w));

    // Переводы составлены Claude Code; «проверено» ставит только человек
    [Fact]
    public void Claude_translations_are_unreviewed_and_have_a_source() =>
        Assert.All(File, e =>
        {
            Assert.False(e.Reviewed || e.Translations.Values.Any(t => t.Reviewed == true), e.Term);
            Assert.All(e.Translations, t => Assert.Contains(t.Value.Source, new[] { "BMJ", "draft" }));
            // Официальные переводы законов BMJ — только английские
            Assert.All(e.Translations.Where(t => t.Key != "en"), t => Assert.Equal("draft", t.Value.Source));
        });

    private static readonly IReadOnlyList<GlossaryTerm> Terms =
    [
        new("Mietminderung", 536, new Dictionary<string, GlossaryTranslation> { ["ru"] = new("снижение арендной платы", null, false) }),
        new("Kündigung", null, new Dictionary<string, GlossaryTranslation> { ["ru"] = new("расторжение договора", "увольнение", false) }),
        new("Duldung", 900, new Dictionary<string, GlossaryTranslation> { ["ru"] = new("приостановление депортации", null, false) }),
        new("Mietsicherheit", 551, new Dictionary<string, GlossaryTranslation> { ["en"] = new("rent security deposit", null, false) }),
    ];

    private static readonly List<(int NormId, string Text)> Norms =
    [
        (573, "(1) Der Vermieter kann nur kündigen, wenn … (3) Die Gründe für ein berechtigtes Interesse sind in dem Kündigungsschreiben anzugeben."),
        (536, "(1) Hat die Mietsache … einen Mangel …"),
    ];

    [Fact]
    public void Selects_terms_of_shown_norms_first_then_by_text()
    {
        var selected = TermGlossary.Select(Terms, Norms, "ru", 10);
        // Mietminderung — основная норма показана; Kündigung — «Kündigungsschreiben» в тексте; Duldung — нет;
        // Mietsicherheit — нет перевода на русский
        Assert.Equal(["Mietminderung", "Kündigung"], selected.Select(t => t.Term));
        Assert.Equal("увольнение", selected[1].Note);
    }

    [Theory]
    [InlineData("de")]
    [InlineData(null)]
    public void German_or_unknown_question_gets_no_translations(string? language) =>
        Assert.Empty(TermGlossary.Select(Terms, Norms, language, 10));

    [Fact]
    public void Limit_is_respected() => Assert.Single(TermGlossary.Select(Terms, Norms, "ru", 1));

    [Fact]
    public void Glossary_block_only_when_terms_selected()
    {
        var norms = new List<ContextNorm> { new(536, "bgb", "536", "§ 536 BGB", null, "BGB", "(1) …") };
        Assert.DoesNotContain("<glossary>", ConsultationPrompt.BuildUser("Можно платить меньше?", norms));

        var user = ConsultationPrompt.BuildUser("Можно платить меньше?", norms, null,
            [new SelectedTerm("Mietminderung", "снижение арендной платы", null), new SelectedTerm("Kündigung", "расторжение договора", "увольнение")]);
        Assert.Contains("<glossary>", user);
        Assert.Contains("- Mietminderung → снижение арендной платы", user);
        Assert.Contains("- Kündigung → расторжение договора (увольнение)", user);
        Assert.True(user.IndexOf("<glossary>", StringComparison.Ordinal) < user.IndexOf("<question>", StringComparison.Ordinal));
    }
}
