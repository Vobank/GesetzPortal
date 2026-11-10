using GesetzPortal.Infrastructure.Cases;
using GesetzPortal.Infrastructure.Packages;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using GesetzPortal.Tests.Translation;

namespace GesetzPortal.Tests.Packages;

/// <summary>
/// «Дело» (решения владельца 08.11.2026, Q28): номера дел, первое уточнение бесплатно, удаление сразу и целиком (только
/// своё), удаление вместе с аккаунтом, срок хранения — 3 месяца после последнего вопроса. Временная база PostgreSQL.
/// </summary>
public class CaseStoreTests
{
    private sealed class ManualTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static NewCaseEntry Entry(string q) => new(q, "Answer", "Ja.", "[]", "[]", "test", Charged: false);

    [DbFact]
    public async Task Cases_number_follow_ups_delete_and_expire()
    {
        await CreditLedgerDbTests.WithTempDatabaseAsync(async options =>
        {
            var offer = PackageOffer.Load();
            var time = new ManualTime(new DateTimeOffset(2026, 11, 8, 12, 0, 0, TimeSpan.Zero));
            var ct = CancellationToken.None;
            Guid anna, bert;
            await using (var db = new GesetzPortalDbContext(options))
            {
                var ledger = new CreditLedger(db, offer, time);
                anna = (await ledger.SignInAsync(db, "anna@example.de", ct)).Id;
                bert = (await ledger.SignInAsync(db, "bert@example.de", ct)).Id;
            }
            CaseStore Store(GesetzPortalDbContext db) => new(db, offer, time);

            Guid first, second;
            await using (var db = new GesetzPortalDbContext(options))
            {
                var store = Store(db);
                first = (await store.CreateAsync(anna, "ru", Entry("Сломался кран — можно платить меньше?"), ct)).Id;
                second = (await store.CreateAsync(anna, "ru", Entry("Сколько дней отпуска?"), ct)).Id;
                var c = (await store.GetAsync(anna, first, ct))!;
                Assert.Equal(1, c.Number);
                Assert.Equal("Сломался кран — можно платить меньше?", c.Title);
                Assert.Equal(2, (await store.GetAsync(anna, second, ct))!.Number);
                Assert.Equal(1, (await store.CreateAsync(bert, "de", Entry("Frage"), ct)).Number);   // у каждого — свои номера

                // Первое уточнение бесплатно, второе — уже из пакета
                Assert.True(store.NextFollowUpIsFree(c));
                await store.AddAsync(anna, first, Entry("Нужно ли сообщить хозяину?"), ct);
                c = (await store.GetAsync(anna, first, ct))!;
                Assert.Equal([1, 2], c.Entries.Select(e => e.Position));
                Assert.False(store.NextFollowUpIsFree(c));

                // Чужое дело не видно и не удаляется
                Assert.Null(await store.GetAsync(bert, first, ct));
                Assert.False(await store.DeleteAsync(bert, first, ct));
                Assert.Equal(2, (await store.ListAsync(anna, ct)).Count);

                // Удаление — сразу и целиком, вместе с разделами
                Assert.True(await store.DeleteAsync(anna, second, ct));
                Assert.Null(await store.GetAsync(anna, second, ct));
                Assert.False(await db.CaseEntries.AnyAsync(e => e.CaseId == second, ct));
            }

            // Срок: 3 месяца после последнего вопроса — уточнение продлевает
            time.Now = time.Now.AddMonths(3).AddDays(-1);
            await using (var db = new GesetzPortalDbContext(options))
            {
                Assert.Equal(0, await Store(db).DeleteExpiredAsync(ct));
                Assert.NotNull(await Store(db).GetAsync(anna, first, ct));
            }
            time.Now = time.Now.AddDays(2);
            await using (var db = new GesetzPortalDbContext(options))
            {
                Assert.Null(await Store(db).GetAsync(anna, first, ct));        // истёкшее не показывается сразу
                Assert.Equal(2, await Store(db).DeleteExpiredAsync(ct));      // дело Анны и дело Берта
                Assert.False(await db.CaseEntries.AnyAsync(ct));
            }

            // Удаление аккаунта удаляет и дела
            await using (var db = new GesetzPortalDbContext(options))
            {
                await Store(db).CreateAsync(bert, "de", Entry("Noch eine Frage"), ct);
                await new CreditLedger(db, offer, time).DeleteAccountAsync(bert, ct);
                Assert.False(await db.ConsultationCases.AnyAsync(c => c.AccountId == bert, ct));
            }
        });
    }
}
