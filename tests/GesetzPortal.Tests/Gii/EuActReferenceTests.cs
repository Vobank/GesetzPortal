using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Gii;

namespace GesetzPortal.Tests.Gii;

/// <summary>
/// Ссылки на акты ЕС с номером акта (D45, 05.11.2026): раньше ссылка обрывалась на «der Verordnung (EU)», номер акта не
/// сохранялся. Теперь у внешней ссылки есть сокращение акта — такое же, как у загруженного с EUR-Lex закона
/// («VO (EU) 2024/1348»), и ReferenceResolver связывает её со статьёй, если акт есть в базе. Тексты — из действующего AsylG.
/// </summary>
public class EuActReferenceTests
{
    [Theory]
    [InlineData("Im Einklang mit Artikel 36 Absatz 1 der Verordnung (EU) 2024/1348 sind Entscheidungen", "36", "1", "VO (EU) 2024/1348")]
    [InlineData("nach Artikel 14 Absatz 1 Buchstabe e der Verordnung (EU) 2024/1347 ist", "14", "1", "VO (EU) 2024/1347")]
    [InlineData("Artikel 43 Absatz 2 der Verordnung (EU) 2024/1351", "43", "2", "VO (EU) 2024/1351")]
    [InlineData("Artikel 3 der Verordnung (EG) Nr. 883/2004", "3", null, "VO (EG) 883/2004")]
    [InlineData("Artikel 4 Absatz 1 der Verordnung (EU) Nr. 995/2010", "4", "1", "VO (EU) 995/2010")]
    [InlineData("Artikel 3 der Durchführungsverordnung (EU) 2019/1234", "3", null, "DVO (EU) 2019/1234")]
    public void Eu_regulation_reference_keeps_the_act(string text, string article, string? paragraph, string act)
    {
        var r = Assert.Single(ReferenceExtractor.Extract(text));
        Assert.True(r.IsExternal);
        Assert.Equal(NormKind.Article, r.Kind);
        Assert.Equal(article, r.NormNumber);
        Assert.Equal(paragraph, r.SubsectionNumber);
        Assert.Equal(act, r.LawAbbreviation);
        Assert.Contains(act.Split(' ')[^1], r.RawText);
    }

    [Fact]
    public void Chain_of_two_acts_from_the_asylum_law()
    {
        // § 74 Abs. 1 AsylG: «im Einklang mit Artikel 67 Absatz 7 Buchstabe b der Verordnung (EU) 2024/1348 und mit Artikel 43
        // Absatz 2 der Verordnung (EU) 2024/1351»
        var refs = ReferenceExtractor.Extract(
            "muss im Einklang mit Artikel 67 Absatz 7 Buchstabe b der Verordnung (EU) 2024/1348 und mit Artikel 43 Absatz 2 der Verordnung (EU) 2024/1351 innerhalb von zwei Wochen");
        Assert.Equal([("67", "VO (EU) 2024/1348"), ("43", "VO (EU) 2024/1351")], refs.Select(r => (r.NormNumber, r.LawAbbreviation!)));
    }

    [Fact]
    public void Two_articles_of_one_act()
    {
        var refs = ReferenceExtractor.Extract("die Artikel 65 und 66 der Verordnung (EU) 2024/1348 sowie");
        Assert.Equal(["65", "66"], refs.Select(r => r.NormNumber));
        Assert.All(refs, r => Assert.Equal("VO (EU) 2024/1348", r.LawAbbreviation));
    }

    // Директива нового образца (D45, решение владельца 05.11.2026: загрузить 2024/1346) — § 8 und § 70a AsylG
    [Fact]
    public void Eu_directive_of_new_style_keeps_the_act()
    {
        var refs = ReferenceExtractor.Extract("nach Artikeln 24 und 25 der Richtlinie (EU) 2024/1346 und nach Artikel 20 Absatz 1 Satz 1 der Verordnung (EU) 2024/1348");
        Assert.Equal([("24", "RL (EU) 2024/1346"), ("25", "RL (EU) 2024/1346"), ("20", "VO (EU) 2024/1348")],
            refs.Select(r => (r.NormNumber, r.LawAbbreviation!)));
        Assert.Equal("RL (EU) 2024/1346", Assert.Single(ReferenceExtractor.Extract("Artikel 2 Nummer 3 der Richtlinie (EU) 2024/1346")).LawAbbreviation);
    }

    [Theory]
    [InlineData("Artikel 2 der Richtlinie 2013/33/EU")]
    [InlineData("Artikel 3 der Durchführungsverordnung (EU) Nr. 1")]
    public void Directives_and_acts_without_a_number_stay_external_without_link(string text)
    {
        var r = Assert.Single(ReferenceExtractor.Extract(text));
        Assert.True(r.IsExternal);
        Assert.Null(r.LawAbbreviation);
    }

    [Fact]
    public void Section_before_an_eu_act_stays_in_its_own_law()
    {
        var refs = ReferenceExtractor.Extract("nach § 5 und Artikel 3 der Verordnung (EU) 2020/1784");
        Assert.False(refs.Single(r => r.NormNumber == "5").IsExternal);
        Assert.Equal("VO (EU) 2020/1784", refs.Single(r => r.NormNumber == "3").LawAbbreviation);
    }
}
