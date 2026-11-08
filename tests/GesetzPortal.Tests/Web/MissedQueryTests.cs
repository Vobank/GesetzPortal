using GesetzPortal.Core.Feedback;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Infrastructure.Reading;
using GesetzPortal.Tests.Packages;
using GesetzPortal.Tests.Translation;
using GesetzPortal.Web.Consultation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace GesetzPortal.Tests.Web;

/// <summary>«Не нашли? Отправить вопрос» (Q26, 08.11.2026).</summary>
public class MissedQueryTests
{
    private sealed class ManualTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void Off_by_default_and_rate_limited_like_error_reports()
    {
        Assert.False(new MissedQueryOptions().Enabled);
        Assert.Equal("fehler", SecurityHeaders.Kind("/ru/frage-senden/absenden", "POST"));
        Assert.Null(SecurityHeaders.Kind("/ru/frage-senden", "GET"));
    }

    [Fact]
    public void Delete_code_is_eight_unambiguous_characters_and_accepts_typing_variants()
    {
        var codes = Enumerable.Range(0, 200).Select(_ => MissedQueryStore.NewCode()).ToList();
        Assert.All(codes, c => Assert.Matches("^[A-HJKMNP-Z2-9]{8}$", c));
        Assert.True(codes.Distinct().Count() > 190);
        Assert.Equal("K7Q2XPMA", MissedQueryStore.NormalizeCode(" k7q2-xpma "));
    }

    [Fact]
    public void Site_wide_limit_per_ten_minutes()
    {
        var time = new ManualTime(new DateTimeOffset(2026, 11, 8, 12, 0, 0, TimeSpan.Zero));
        var limiter = new MissedQueryLimiter(time);
        for (var i = 0; i < MissedQueryLimiter.MaxPerWindow; i++) Assert.True(limiter.TryAcquire());
        Assert.False(limiter.TryAcquire());
        time.Now = time.Now + MissedQueryLimiter.Window;
        Assert.True(limiter.TryAcquire());
    }

    // Нормы, которые показал поиск, — в памяти по номеру поиска, не из формы
    [Fact]
    public void Shown_norms_are_kept_with_the_search_link()
    {
        var store = new SearchQueryStore(new MemoryCache(new MemoryCacheOptions { SizeLimit = 100 }));
        var id = store.Add("Kündigung Wohnung");
        store.SetShown(id, ["§ 573 BGB", "§ 574 BGB"]);
        Assert.Equal(["§ 573 BGB", "§ 574 BGB"], store.Shown(id));
        Assert.Empty(store.Shown("unbekannt"));
        Assert.Empty(store.Shown(null));
    }

    [Fact]
    public void Form_link_carries_only_the_search_number_and_kind() =>
        Assert.Equal("/ru/frage-senden?art=nichts&suche=Ab3xYz012345", MissedQueries.FormUrl("ru", "Ab3xYz012345", MissedQueryKind.NothingFound));

    [DbFact]
    public async Task Stored_without_personal_data_deleted_by_code_and_after_half_a_year()
    {
        await CreditLedgerDbTests.WithTempDatabaseAsync(async options =>
        {
            var time = new ManualTime(new DateTimeOffset(2026, 11, 8, 12, 0, 0, TimeSpan.Zero));
            var ct = CancellationToken.None;
            string code;
            await using (var db = new GesetzPortalDbContext(options))
            {
                var store = new MissedQueryStore(db, time);
                code = await store.AddAsync(new string('x', 1500), "ru", MissedQueryKind.NotFitting, ["§ 573 BGB", "§ 574 BGB"], ct);
                var saved = await db.MissedQueries.SingleAsync();
                Assert.Equal(1000, saved.Text.Length);
                Assert.Equal("§ 573 BGB; § 574 BGB", saved.ShownNorms);
                Assert.Equal(code, saved.DeleteCode);
                Assert.False(await store.DeleteByCodeAsync("AAAAAAAA", ct));
                Assert.True(await store.DeleteByCodeAsync(code.ToLowerInvariant(), ct));
                Assert.Equal(0, await store.CountAsync(ct));
            }
            await using (var db = new GesetzPortalDbContext(options))
            {
                var store = new MissedQueryStore(db, time);
                await store.AddAsync("alt", "de", MissedQueryKind.NothingFound, [], ct);
                time.Now = time.Now + MissedQueryStore.Retention - TimeSpan.FromDays(1);
                Assert.Equal(0, await store.DeleteOldAsync(ct));
                time.Now = time.Now + TimeSpan.FromDays(2);
                Assert.Equal(1, await store.DeleteOldAsync(ct));
            }
        });
    }
}
