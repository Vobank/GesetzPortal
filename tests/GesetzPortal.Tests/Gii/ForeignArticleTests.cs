using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Import;

namespace GesetzPortal.Tests.Gii;

/// <summary>«Artikel N» без закона из закона без статей — ссылка на другой акт (D34, качество данных 04.11.2026).</summary>
public class ForeignArticleTests
{
    [Theory]
    [InlineData(NormKind.Article, true, false, true)]    // HolzSiG: «entgegen Artikel 4 Absatz 1 … der Verordnung (EU) Nr. 995/2010»
    [InlineData(NormKind.Article, true, true, false)]    // в законе со статьями (GG, EGBGB) — своя статья
    [InlineData(NormKind.Article, false, false, false)]  // закон назван — ищется в нём
    [InlineData(NormKind.Section, true, false, false)]   // «§ N» — своя норма
    public void Bare_article_in_a_section_only_law_is_external(NormKind kind, bool withoutLaw, bool lawHasArticles, bool expected) =>
        Assert.Equal(expected, ReferenceResolver.IsForeignArticle(kind, withoutLaw, lawHasArticles));

    [Theory]
    [InlineData("DSGVO", true)]
    [InlineData("DS-GVO", true)]
    [InlineData("CRR", true)]
    [InlineData("EuGVVO", true)]
    [InlineData("BGB", false)]
    [InlineData("SGB 6", false)]
    public void Eu_and_international_abbreviations_are_external(string abbreviation, bool expected) =>
        Assert.Equal(expected, ReferenceResolver.IsForeignAbbreviation(abbreviation));
}
