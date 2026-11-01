using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Search;

namespace GesetzPortal.Tests.Search;

/// <summary>Какие абзацы получают векторы: только ядро консультации или все законы (Embeddings:AllLaws).</summary>
public class EmbeddingIndexerTests
{
    private static Subsection Make(bool core, bool current) => new()
    {
        Text = "Text",
        NormVersion = new NormVersion
        {
            ContentHash = "h",
            ValidTo = current ? null : new DateOnly(2020, 1, 1),
            Norm = new Norm
            {
                SourceId = "BJNR000000000BJNE000100000",
                Designation = "§ 1",
                Law = new Law
                {
                    Slug = "x",
                    SourceSlug = "x",
                    Abbreviation = "X",
                    Title = "X-Gesetz",
                    IsConsultationEnabled = core,
                },
            },
        },
    };

    [Theory]
    [InlineData(false, true, true, true)]    // ядро, действующая редакция — всегда
    [InlineData(false, false, true, false)]  // закон вне ядра — только при AllLaws
    [InlineData(true, false, true, true)]
    [InlineData(true, true, false, false)]   // закрытая редакция — никогда
    [InlineData(true, false, false, false)]
    public void Scope_depends_on_all_laws_setting(bool allLaws, bool core, bool current, bool expected)
    {
        var inScope = EmbeddingIndexer.InScope(allLaws).Compile();

        Assert.Equal(expected, inScope(Make(core, current)));
    }

    [Fact]
    public void All_laws_is_off_by_default()
    {
        Assert.False(new EmbeddingOptions().AllLaws);
    }
}
