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
        Assert.False(new QueryRewriteOptions { Mode = "Auto" }.OnRequest);
    }
}
