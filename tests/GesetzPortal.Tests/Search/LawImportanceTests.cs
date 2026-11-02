using GesetzPortal.Infrastructure.Search;

namespace GesetzPortal.Tests.Search;

/// <summary>«Вес» закона для поиска на сайте (S11): множитель оценки нормы по числу ссылающихся законов.</summary>
public class LawImportanceTests
{
    [Theory]
    [InlineData(0, 0.15)]
    [InlineData(-1, 0.15)]
    [InlineData(400, 0)]
    public void No_boost_without_references_or_weight(int citingLaws, double weight) =>
        Assert.Equal(1, LawImportance.Factor(citingLaws, weight));

    [Fact]
    public void Full_weight_at_and_above_the_reference_count()
    {
        Assert.Equal(1.15, LawImportance.Factor(LawImportance.FullWeightCount, 0.15), 10);
        Assert.Equal(1.15, LawImportance.Factor(426, 0.15), 10); // BGB — не больше полного веса
    }

    [Fact]
    public void Grows_with_references_but_flattens()
    {
        var narrow = LawImportance.Factor(5, 0.15);    // VDuG
        var medium = LawImportance.Factor(52, 0.15);   // PatG
        var major = LawImportance.Factor(309, 0.15);   // ZPO
        Assert.True(1 < narrow && narrow < medium && medium < major);
        // Логарифм: разница между 0 и 52 законами больше, чем между 52 и 309
        Assert.True(medium - 1 > major - medium);
    }

    [Fact]
    public void Site_search_uses_main_laws_block_without_weight_by_default() // решение владельца Q20
    {
        Assert.Equal(0, new SearchOptions().LawImportanceWeight);
        Assert.Equal(MainLawsBlock.WithinPage, new SearchOptions().MainLawsBlock);
    }
}
