using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.EurLex;

namespace GesetzPortal.Tests.EurLex;

/// <summary>
/// Приложения актов ЕС (D45c) — настоящий фрагмент сводной редакции (EU) 2024/1348 от 27.02.2026: Art. 62 (ссылка на
/// Anhang II), Art. 78 (ссылка на Anhang I), Anhang I «Entsprechungstabelle» (первые строки) и Anhang II — список
/// безопасных стран происхождения, добавленный регламентом (EU) 2026/464, с официальной сноской к «Kosovo».
/// </summary>
public class EurLexAnnexTests
{
    private static readonly Lazy<EurLexDocument> Doc = new(() =>
    {
        using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "EurLex", "Real", "02024R1348-20260227-anhang.xhtml"));
        return EurLexParser.ParseDocument(stream);
    });

    private static GesetzPortal.Infrastructure.Gii.GiiNorm Norm(string number) => Doc.Value.Law.Norms.Single(n => n.Number == number);

    [Fact]
    public void Annexes_come_after_articles()
    {
        Assert.Equal(["62", "78", "anhang-i", "anhang-ii"], Doc.Value.Law.Norms.Select(n => n.Number));
        var annex = Norm("anhang-ii");
        Assert.Equal(NormKind.Annex, annex.Kind);
        Assert.Equal("Anhang II", annex.Designation);
        Assert.Equal("VO-EU-2024-1348/anx_II", annex.SourceId);
        Assert.Equal("Entsprechungstabelle", Norm("anhang-i").Title);
    }

    [Fact]
    public void Safe_countries_list_is_only_the_text_of_the_law()
    {
        var s = Assert.Single(Norm("anhang-ii").Subsections);
        Assert.Equal(
            "Die folgenden Drittstaaten werden auf Unionsebene als sichere Herkunftsländer bestimmt:\nBangladesch\nKolumbien\nÄgypten\n"
            + "Indien\nKosovo (1)\nMarokko\nTunesien\n(1) Diese Bestimmung berührt nicht die Standpunkte zum Status und steht im Einklang "
            + "mit der Resolution 1244/1999 des VN-Sicherheitsrates und dem Gutachten des Internationalen Gerichtshofs zur "
            + "Unabhängigkeitserklärung des Kosovos.", s.Text);
        Assert.Contains("<p>Kosovo (1)</p>", s.Html);
        Assert.Contains("<p class=\"gp-note\">(1) Diese Bestimmung", s.Html);
    }

    [Fact]
    public void Correlation_table_is_a_table()
    {
        var s = Assert.Single(Norm("anhang-i").Subsections);
        Assert.StartsWith("<div class=\"gp-table\"><table><tbody><tr><td>", s.Html);
        Assert.Contains("Richtlinie 2013/32/EU | Diese Verordnung", s.Text);
    }

    [Fact]
    public void Articles_link_to_their_annexes()
    {
        var art62 = Norm("62").Subsections.SelectMany(s => s.References).Where(r => r.Kind == NormKind.Annex).ToList();
        Assert.Equal("anhang-ii", Assert.Single(art62).NormNumber);
        Assert.True(art62[0].IsInternal);
        Assert.Contains(Norm("78").Subsections.SelectMany(s => s.References), r => r.Kind == NormKind.Annex && r.NormNumber == "anhang-i");
    }
}
