using System.Text.RegularExpressions;
using GesetzPortal.Infrastructure.Glossary;
using GesetzPortal.Infrastructure.Letters;

namespace GesetzPortal.Tests.Learning;

/// <summary>Словарь писем (E8): черновик, каждое утверждение — с нормой, немецкий B1, слова — из глоссария.</summary>
public partial class LetterCatalogTests
{
    private static readonly LetterCatalogData Catalog = LetterCatalog.Load();

    // E11: первые 5 писем (3 от арендодателя); E13 (05.11.2026): остальные письма плана — всего 37 в 9 группах; Krankenkasse и Meldebehörde (05.11.2026, вечер) — 43 в 11
    [Fact]
    public void All_letters_of_the_plan_in_eleven_groups()
    {
        Assert.Equal(43, Catalog.Letters.Count);
        Assert.Equal(Catalog.Letters.Count, Catalog.Letters.Select(l => l.Key).Distinct().Count());
        Assert.All(new[] { "mieterhoehung", "betriebskostenabrechnung", "kuendigung-vermieter", "jobcenter-einladung", "anhoerung" },
            key => Assert.Contains(Catalog.Letters, l => l.Key == key));
        Assert.Equal(["mieterhoehung", "betriebskostenabrechnung", "kuendigung-vermieter"], Catalog.Letters.Take(3).Select(l => l.Key));
        Assert.Equal(11, Catalog.Letters.Select(l => l.Group.De).Distinct().Count());
        Assert.StartsWith("ENTWURF", Catalog.Status);
    }

    // Решение владельца 05.11.2026: каждое утверждение — со ссылкой на норму из базы (наличие норм в базе проверено при записи)
    [Fact]
    public void Every_statement_has_a_norm_reference()
    {
        Assert.All(Catalog.Letters.SelectMany(l => l.Statements.Select(s => (l.Key, s))), x =>
        {
            Assert.NotEmpty(x.s.Refs ?? []);
            Assert.All(x.s.Refs!, r => Assert.Matches(RefRegex(), r));
            Assert.False(string.IsNullOrWhiteSpace(x.s.De), x.Key);
            Assert.False(string.IsNullOrWhiteSpace(x.s.Ru), x.Key);
        });
    }

    [Fact]
    public void Samples_are_german_and_explained()
    {
        Assert.All(Catalog.Letters, l =>
        {
            Assert.InRange(l.Sample.Count, 2, 6);
            Assert.All(l.Sample, p => Assert.False(string.IsNullOrWhiteSpace(p.Text), l.Key));
            Assert.NotEmpty(l.Recognize);
            Assert.NotEmpty(l.Deadlines);
            Assert.NotEmpty(l.Actions);
        });
    }

    [Fact]
    public void German_texts_use_short_sentences() =>
        Assert.All(Catalog.Letters.SelectMany(l => l.Statements), s =>
        {
            foreach (var sentence in Regex.Split(s.De, @"(?<=[.!?])\s+"))
                Assert.True(Regex.Matches(Regex.Replace(sentence, @"\([^)]*\)", ""), @"\w+").Count <= 22, sentence);
        });

    // Замечания владельца 05.11.2026 (E13): в начале — «Коротко» (что это и главный срок, 1–2 предложения);
    // Beratungshilfe — только в «Где помощь», не в «Что можно сделать»
    [Fact]
    public void Short_block_and_beratungshilfe_only_in_help()
    {
        Assert.All(Catalog.Letters, l =>
        {
            Assert.InRange(Regex.Split(l.Short.De.Trim(), @"(?<=[.!?])\s+").Length, 1, 2);
            Assert.InRange(Regex.Split(l.Short.Ru.Trim(), @"(?<=[.!?])\s+").Length, 1, 2);
            Assert.All(l.Actions, a =>
            {
                Assert.DoesNotContain("Beratungshilfe", a.De);
                Assert.DoesNotContain("berhg 1 1", a.Refs ?? []);
            });
            Assert.Contains(l.Help, h => h.StartsWith("Beratungshilfe"));
        });
    }

    [Fact]
    public void Terms_link_to_the_glossary()
    {
        var glossary = TermGlossarySync.LoadEmbedded().Select(e => e.Term).ToHashSet();
        Assert.All(Catalog.Letters.SelectMany(l => l.Terms.Select(t => (l.Key, t))), x => Assert.True(glossary.Contains(x.t), $"{x.Key}: {x.t}"));
    }

    [GeneratedRegex(@"^[a-z0-9-]+ [0-9]+[a-z]*( [0-9]+[a-z]*)?$")]
    private static partial Regex RefRegex();
}
