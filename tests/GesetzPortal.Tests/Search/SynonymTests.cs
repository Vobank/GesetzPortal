using GesetzPortal.Ai.Consultation;
using GesetzPortal.Infrastructure.Glossary;
using GesetzPortal.Infrastructure.Search;

namespace GesetzPortal.Tests.Search;

public class SynonymMatcherTests
{
    private static readonly IReadOnlyList<SynonymEntry> Entries =
    [
        new("Hartz IV", "de", "Grundsicherungsgeld", "frühere Bezeichnung", false, [1]),
        new("ALG II", "de", "Grundsicherungsgeld", null, false, [1]),
        new("Kaution", "de", "Mietsicherheit", null, false, [2]),
        new("Bescheid", "de", "Verwaltungsakt", null, false, [3]),
        new("разрешение на поселение", "ru", "Niederlassungserlaubnis", null, false, [4]),
        new("возз'єднання сім'ї", "uk", "Familiennachzug", null, false, [5]),
        new("vatandaşlık", "tr", "Einbürgerung", null, false, [6]),
        new("recognised as a refugee", "en", "Zuerkennung der Flüchtlingseigenschaft", null, false, [7]),
        new("Bürgergeld", "de", "Grundsicherungsgeld", null, false, [1]),
        new("развод", "ru", "Ehescheidung", null, false, [8]),
        new("увол*", "ru", "Kündigung des Arbeitsverhältnisses", null, false, [9]),
        new("без билета", "ru", "Erschleichen von Leistungen", null, false, [10]),
    ];

    private static string[] Terms(string text) => SynonymMatcher.Match(text, Entries).Select(m => m.Term).ToArray();

    [Theory]
    [InlineData("Wer bekommt Hartz IV?", "Grundsicherungsgeld")]
    [InlineData("Hartz-IV-Empfänger und Miete", "Grundsicherungsgeld")]
    [InlineData("Bekomme ich ALG II als Student?", "Grundsicherungsgeld")]
    [InlineData("Wann bekomme ich meine Kautionsrückzahlung?", "Mietsicherheit")]   // начало сложного слова
    [InlineData("Ich habe einen Bescheid vom Amt", "Verwaltungsakt")]
    [InlineData("Какие условия нужны для получения бессрочного разрешения на поселение?", "Niederlassungserlaubnis")] // падеж
    [InlineData("Як отримати возз’єднання сім’ї?", "Familiennachzug")]            // другой апостроф
    [InlineData("Alman vatandaşlığına geçmenin şartları nelerdir?", "Einbürgerung")]  // турецкий суффикс
    [InlineData("Who is recognised as a refugee in Germany?", "Zuerkennung der Flüchtlingseigenschaft")]
    [InlineData("Wer erhält BÜRGERGELD?", "Grundsicherungsgeld")]                  // регистр
    [InlineData("Wer erhaelt Buergergeld?", "Grundsicherungsgeld")]                // умляут как ue
    [InlineData("Как оформить развод?", "Ehescheidung")]
    [InlineData("Сколько стоит процедура развода?", "Ehescheidung")]               // 6 букв: основа без одной
    [InlineData("Меня уволили без предупреждения", "Kündigung des Arbeitsverhältnisses")]   // явная основа «увол*»
    [InlineData("Законно ли увольнение?", "Kündigung des Arbeitsverhältnisses")]
    [InlineData("Он ехал без билетов", "Erschleichen von Leistungen")]
    public void Finds_alias(string question, string term) => Assert.Contains(term, Terms(question));

    [Theory]
    [InlineData("Brauche ich eine Bescheinigung vom Arzt?")]   // «Bescheid» ≠ начало «Bescheinigung»
    [InlineData("Was kostet ein Hartz-Brötchen?")]             // «Hartz» без «IV»
    [InlineData("Wie hoch ist die Hundesteuer in München?")]
    [InlineData("ALG ist eine Abkürzung")]                     // «ALG» без «II»
    [InlineData("Разве мне не должны были сообщить?")]          // «Разве» ≠ «развод» (вопрос владельца own-3)
    [InlineData("Он увёл машину")]                              // «увёл» короче основы «увол»
    public void Ignores_unrelated(string question) => Assert.Empty(Terms(question));

    [Fact]
    public void One_match_per_term()
    {
        var matches = SynonymMatcher.Match("Hartz IV, ALG II oder Bürgergeld?", Entries);
        Assert.Single(matches);
        Assert.Equal("Grundsicherungsgeld", matches[0].Term);
    }
}

public class SynonymFileTests
{
    private static readonly IReadOnlyList<SynonymFileEntry> File = GlossarySync.LoadEmbedded();

    [Fact]
    public void File_parses_and_is_not_empty() => Assert.True(File.Count >= 50);

    // Записи составлены Claude Code и не проверены юристом — пометку снимает только человек
    [Fact]
    public void Entries_made_by_claude_are_unreviewed() =>
        Assert.All(File, e => Assert.False(e.Reviewed || e.Aliases.Any(a => a.Reviewed == true)));

    [Fact]
    public void Every_term_has_norms_and_aliases() =>
        Assert.All(File, e =>
        {
            Assert.NotEmpty(e.Norms);
            Assert.NotEmpty(e.Aliases);
            Assert.All(e.Norms, n => Assert.Matches(@"^[a-z0-9-]+/[0-9]+[a-z]*$", n));
        });

    [Fact]
    public void Alias_languages_are_site_languages() =>
        Assert.All(File.SelectMany(e => e.Aliases), a => Assert.True(GesetzPortal.Core.Localization.SupportedLanguages.IsSupported(a.Lang), a.Text));

    [Fact]
    public void No_alias_twice() =>
        Assert.DoesNotContain(File.SelectMany(e => e.Aliases).GroupBy(a => (a.Text.ToLowerInvariant(), a.Lang)), g => g.Count() > 1);

    [Theory]
    [InlineData("Grundsicherungsgeld", "grundsicherungsgeld")]
    [InlineData("Übertragung und Abgeltung des Urlaubs", "uebertragung-und-abgeltung-des-urlaubs")]
    [InlineData("Glaubens- und Gewissensfreiheit", "glaubens-und-gewissensfreiheit")]
    public void Slugs(string term, string slug) => Assert.Equal(slug, GlossarySync.Slugify(term));
}

public class ConsultationTermsTests
{
    [Fact]
    public void Terms_block_only_when_dictionary_matched()
    {
        var norms = new List<ContextNorm> { new(1, "sgb-ii", "19", "§ 19 SGB II", null, "SGB II", "(1) …") };
        var without = ConsultationPrompt.BuildUser("Wer bekommt Hartz IV?", norms);
        Assert.DoesNotContain("<terms>", without);

        var with = ConsultationPrompt.BuildUser("Wer bekommt Hartz IV?", norms,
            [new ContextTerm("Hartz IV", "Grundsicherungsgeld", "Frühere Bezeichnung.")]);
        Assert.Contains("<terms>", with);
        Assert.Contains("\"Hartz IV\" → Grundsicherungsgeld. Frühere Bezeichnung.", with);
    }
}
