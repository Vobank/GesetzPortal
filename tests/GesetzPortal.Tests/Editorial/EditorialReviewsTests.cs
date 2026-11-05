using GesetzPortal.Infrastructure.Editorial;
using GesetzPortal.Infrastructure.Glossary;
using GesetzPortal.Infrastructure.Learning;
using GesetzPortal.Infrastructure.Letters;
using GesetzPortal.Infrastructure.Topics;

namespace GesetzPortal.Tests.Editorial;

/// <summary>Пометка текстов ИИ и проверки редакцией (D42, Art. 50 Abs. 4 AI Act).</summary>
public class EditorialReviewsTests
{
    [Fact]
    public void ReviewCountsOnlyForUnchangedText()
    {
        string?[] text = ["Erklärung", null, "zweiter Teil"];
        var reviews = new EditorialReviews([new EditorialReview("test", "I-001", "ru", EditorialReviews.Hash(text), new DateOnly(2026, 11, 5))]);
        Assert.Equal(new DateOnly(2026, 11, 5), reviews.ReviewedOn("test", "I-001", "ru", ["  Erklärung ", null, "zweiter Teil"]));
        Assert.Null(reviews.ReviewedOn("test", "I-001", "ru", ["Erklärung (geändert)", null, "zweiter Teil"]));
        Assert.Null(reviews.ReviewedOn("test", "I-001", "de", text));
        Assert.Null(reviews.ReviewedOn("test", "I-002", "ru", text));
    }

    [Fact]
    public void LatestReviewWins()
    {
        string?[] text = ["a"];
        var reviews = new EditorialReviews([
            new EditorialReview("topic", "wohnen", "ru", EditorialReviews.Hash(text), new DateOnly(2026, 11, 5)),
            new EditorialReview("topic", "wohnen", "ru", EditorialReviews.Hash(text), new DateOnly(2026, 12, 1)),
        ]);
        Assert.Equal(new DateOnly(2026, 12, 1), reviews.ReviewedOn("topic", "wohnen", "ru", text));
    }

    [Fact]
    public void TextLanguage_RuOrGerman() =>
        Assert.Equal(["ru", "de", "de"], new[] { "ru", "de", "en" }.Select(AiContentParts.TextLang));

    /// <summary>
    /// Каждая запись реестра относится к существующему тексту и совпадает с ним: текст изменили после проверки — запись
    /// нужно убрать или проверить заново (иначе на сайте пометка «проверено» молча пропадёт).
    /// </summary>
    [Fact]
    public void EmbeddedRegistry_MatchesCurrentTexts()
    {
        var registry = EditorialReviews.Load();
        var topics = new TopicCatalog().Topics.ToDictionary(t => t.Slug);
        var questions = EinbuergerungstestCatalog.Load().ById;
        var glossary = TermGlossarySync.LoadEmbedded().ToDictionary(e => e.Term);
        var letters = LetterCatalog.Load().Letters.ToDictionary(l => l.Key);
        foreach (var r in registry.All)
        {
            Assert.Contains(r.Kind, AiContentKind.All);
            IEnumerable<string?> parts = r.Kind switch
            {
                AiContentKind.Topic => AiContentParts.Topic(topics[r.Id], r.Lang),
                AiContentKind.TestExplanation => AiContentParts.Explanation(questions[r.Id], r.Lang),
                AiContentKind.Glossary => AiContentParts.Glossary(r.Id, glossary[r.Id].Translations.GetValueOrDefault(r.Lang)?.Text,
                    glossary[r.Id].Translations.GetValueOrDefault(r.Lang)?.Note, glossary[r.Id].Definition),
                _ => AiContentParts.Letter(letters[r.Id], r.Lang),
            };
            Assert.True(registry.ReviewedOn(r.Kind, r.Id, r.Lang, parts) is not null, $"{r.Kind} {r.Id} {r.Lang}: текст изменился после проверки {r.Date}");
        }
    }
}
