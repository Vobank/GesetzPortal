using GesetzPortal.Ai.Search;
using GesetzPortal.Web.Consultation;
using Microsoft.Extensions.Caching.Memory;

namespace GesetzPortal.Tests.Web;

/// <summary>«Искать точнее» по кнопке (решение владельца 07.11.2026, P9): модель — только после явного нажатия.</summary>
public class PreciseSearchTests
{
    [Fact]
    public void Store_keeps_the_precise_flag_and_old_callers_still_work()
    {
        var store = new SearchQueryStore(new MemoryCache(new MemoryCacheOptions { SizeLimit = 100 }));
        var plain = store.Add("Kündigung Wohnung");
        var precise = store.Add("Kündigung Wohnung", precise: true);
        Assert.True(store.TryGet(plain, out var q1, out var p1));
        Assert.True(store.TryGet(precise, out _, out var p2));
        Assert.Equal("Kündigung Wohnung", q1);
        Assert.False(p1);
        Assert.True(p2);
        Assert.True(store.TryGet(precise, out var q3));
        Assert.Equal("Kündigung Wohnung", q3);
    }

    [Fact]
    public void Rewriting_is_on_request_by_default_automatic_only_when_set() 
    {
        Assert.True(new QueryRewriteOptions().OnRequest);
        // Решение владельца 07.11.2026 (S21): нормы от модели — с защитой по близости, далёкие — с 6-го места
        Assert.Equal("Norms", new QueryRewriteOptions().Prompt);
        Assert.Equal(6, new GesetzPortal.Infrastructure.Search.SearchOptions().FarCandidatePosition);
        Assert.False(new QueryRewriteOptions { Mode = "Auto" }.OnRequest);
    }
}

/// <summary>Нормы-кандидаты модели (замер 07.11.2026): строка NORMS разбирается отдельно и не попадает в запрос.</summary>
public class RewriteNormsParseTests
{
    [Fact]
    public void Norms_line_is_parsed_separately()
    {
        var r = QueryRewritePrompt.Parse("LEGAL: yes\nQUERY: Hausfriedensbruch Strafmündigkeit Jugendliche\nNORMS: § 123 StGB; § 19 StGB; § 3 JGG");
        Assert.NotNull(r);
        Assert.Equal("Hausfriedensbruch Strafmündigkeit Jugendliche", r!.Query);
        Assert.Equal("§ 123 StGB; § 19 StGB; § 3 JGG", r.Norms);
    }

    [Fact]
    public void Empty_norms_line_means_none() =>
        Assert.Null(QueryRewritePrompt.Parse("LEGAL: yes\nQUERY: Mietminderung Mangel\nNORMS:")!.Norms);

    [Fact]
    public void Norms_prompt_is_selectable() => Assert.Contains("NORMS", QueryRewritePrompt.For("Norms"));
}

/// <summary>
/// Защита норм от модели (решение владельца 07.11.2026, S21): норма, названная моделью, но далёкая от вопроса по смыслу,
/// не встаёт в первую пятёрку — идёт с 6-го места; найденная обычным поиском в пятёрке остаётся на своём месте.
/// </summary>
public class FarCandidateTests
{
    [Fact]
    public void Far_candidates_go_right_after_the_first_five_in_model_order()
    {
        int[] top = [1, 2, 3, 4, 5, 6, 7, 8];
        var placed = GesetzPortal.Infrastructure.Search.LawSearch.PlaceFarCandidates(top, far: [40, 30], position: 6, limit: 8);
        Assert.Equal([1, 2, 3, 4, 5, 40, 30, 6], placed);
    }

    [Fact]
    public void Far_candidate_already_in_the_first_five_by_itself_stays()
    {
        int[] top = [1, 40, 3, 4, 5, 30, 7];
        var placed = GesetzPortal.Infrastructure.Search.LawSearch.PlaceFarCandidates(top, far: [40, 30], position: 6, limit: 20);
        Assert.Equal([1, 40, 3, 4, 5, 30, 7], placed);
    }

    [Fact]
    public void Short_list_gets_far_candidates_at_the_end()
    {
        var placed = GesetzPortal.Infrastructure.Search.LawSearch.PlaceFarCandidates([1, 2], far: [9], position: 6, limit: 20);
        Assert.Equal([1, 2, 9], placed);
    }
}
