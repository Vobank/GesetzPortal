using System.Net.Mail;
using GesetzPortal.Core.Packages;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Infrastructure.Packages;

/// <summary>Результат отзыва договора.</summary>
public sealed record WithdrawalResult(PackageOrder Order, int UnusedCredits, int RefundCents);

/// <summary>
/// Учёт консультаций (шаг h, 07.11.2026): аккаунты, журнал начислений и списаний, заказы, оплата, отзыв. Журнал только
/// дополняется; остаток — сумма записей. Списание — до вызова модели, под блокировкой строки аккаунта (две вкладки не
/// уведут остаток в минус); не было ответа по существу — возврат отдельной записью.
/// </summary>
public sealed class CreditLedger(GesetzPortalDbContext db, PackageOffer offer, TimeProvider time)
{
    /// <summary>Адрес для входа: нижний регистр, без пробелов; null — не похож на e-mail.</summary>
    public static string? NormalizeEmail(string? input)
    {
        var email = input?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(email) || email.Length > 254 || email.Contains(' ')) return null;
        return MailAddress.TryCreate(email, out var parsed) && parsed.Address == email && email.Contains('.', StringComparison.Ordinal)
            ? email : null;
    }

    /// <summary>
    /// Адрес для учёта бесплатных ответов: «Name+metka@x.de» = «name@x.de»; у Gmail точки в имени не важны
    /// («a.b@gmail.com» = «ab@gmail.com», googlemail.com = gmail.com).
    /// </summary>
    public static string CanonicalEmail(string email)
    {
        var at = email.LastIndexOf('@');
        if (at <= 0) return email.ToLowerInvariant();
        var local = email[..at].ToLowerInvariant();
        var domain = email[(at + 1)..].ToLowerInvariant();
        var plus = local.IndexOf('+');
        if (plus > 0) local = local[..plus];
        if (domain is "gmail.com" or "googlemail.com")
        {
            local = local.Replace(".", "", StringComparison.Ordinal);
            domain = "gmail.com";
        }
        return local + "@" + domain;
    }

    public static string EmailHash(string email) =>
        Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(CanonicalEmail(email))));

    /// <summary>Вход по e-mail: найти аккаунт или создать (с бесплатными консультациями).</summary>
    public async Task<Accounts.AccountUser> SignInAsync(string email, CancellationToken ct)
    {
        var existing = await db.Users.FirstOrDefaultAsync(a => a.Email == email, ct);
        if (existing is not null) return existing;

        var now = time.GetUtcNow();
        // Временный вход по ссылке (до шага 3 аккаунтов): адрес подтверждён самой ссылкой из письма
        var account = new Accounts.AccountUser
        {
            Id = Guid.NewGuid(), Email = email, NormalizedEmail = email.ToUpperInvariant(), UserName = email,
            NormalizedUserName = email.ToUpperInvariant(), EmailConfirmed = true, SecurityStamp = Guid.NewGuid().ToString("N"),
            ConcurrencyStamp = Guid.NewGuid().ToString(), LockoutEnabled = true, CreatedAt = now,
        };
        db.Users.Add(account);
        // Бесплатные — пока не достигнут общий месячный потолок (Q4, вариант 3). Два входа в одну секунду могут превысить
        // потолок на одну раздачу — допустимо (это предел расходов, а не счёт)
        // Один раз на адрес: «+метка», точки Gmail и «удалить → войти снова» новых бесплатных не дают (проверка 08.11.2026)
        var hash = EmailHash(email);
        if (offer.FreeCreditsOnSignup > 0 && await FreeAvailableAsync(ct) && !await db.FreeGrantClaims.AnyAsync(c => c.EmailHash == hash, ct))
        {
            db.CreditEntries.Add(new CreditEntry { AccountId = account.Id, Kind = CreditEntryKind.FreeGrant, Credits = offer.FreeCreditsOnSignup, CreatedAt = now });
            db.FreeGrantClaims.Add(new FreeGrantClaim { EmailHash = hash, ClaimedAt = now });
        }
        try
        {
            await db.SaveChangesAsync(ct);
            return account;
        }
        catch (DbUpdateException)
        {
            // Две ссылки одновременно: аккаунт уже создан другим запросом
            db.ChangeTracker.Clear();
            return await db.Users.FirstAsync(a => a.Email == email, ct);
        }
    }

    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    /// <summary>Начало текущего месяца по Берлину — в UTC.</summary>
    private DateTimeOffset MonthStartUtc()
    {
        var berlin = TimeZoneInfo.ConvertTime(time.GetUtcNow(), Berlin);
        var start = new DateTime(berlin.Year, berlin.Month, 1, 0, 0, 0, DateTimeKind.Unspecified);
        return new DateTimeOffset(start, Berlin.GetUtcOffset(start)).ToUniversalTime();
    }

    /// <summary>Сколько бесплатных ответов роздано новым аккаунтам в этом месяце (по Берлину).</summary>
    public async Task<int> FreeGrantedThisMonthAsync(CancellationToken ct)
    {
        var from = MonthStartUtc();
        return await db.CreditEntries.Where(e => e.Kind == CreditEntryKind.FreeGrant && e.CreatedAt >= from)
            .SumAsync(e => (int?)e.Credits, ct) ?? 0;
    }

    /// <summary>Получит ли новый аккаунт бесплатные ответы сейчас (месячный потолок не достигнут).</summary>
    public async Task<bool> FreeAvailableAsync(CancellationToken ct) =>
        offer.FreeCreditsOnSignup > 0
        && (offer.FreeCreditsMonthlyCap <= 0 || await FreeGrantedThisMonthAsync(ct) + offer.FreeCreditsOnSignup <= offer.FreeCreditsMonthlyCap);

    /// <summary>Живой аккаунт (не удалённый).</summary>
    public Task<Accounts.AccountUser?> FindAsync(Guid accountId, CancellationToken ct) =>
        db.Users.AsNoTracking().FirstOrDefaultAsync(a => a.Id == accountId && a.DeletedAt == null, ct);

    public async Task<int> BalanceAsync(Guid accountId, CancellationToken ct) =>
        await db.CreditEntries.Where(e => e.AccountId == accountId).SumAsync(e => (int?)e.Credits, ct) ?? 0;

    /// <summary>Списать одну консультацию; null — остатка нет.</summary>
    public async Task<long?> TryConsumeAsync(Guid accountId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await LockAccountAsync(accountId, ct)) return null;
        if (await BalanceAsync(accountId, ct) <= 0) return null;
        var entry = new CreditEntry { AccountId = accountId, Kind = CreditEntryKind.Consumption, Credits = -1, CreatedAt = time.GetUtcNow() };
        db.CreditEntries.Add(entry);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return entry.Id;
    }

    /// <summary>Вернуть списание: ответа по существу не было (пометка — статус, без текста вопроса).</summary>
    public async Task RefundAsync(Guid accountId, long consumptionId, string note, CancellationToken ct)
    {
        var note200 = $"#{consumptionId}: {note}";
        if (note200.Length > 200) note200 = note200[..200];
        db.CreditEntries.Add(new CreditEntry { AccountId = accountId, Kind = CreditEntryKind.Refund, Credits = 1, Note = note200, CreatedAt = time.GetUtcNow() });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Заказ после «zahlungspflichtig bestellen»: цена, число консультаций, версия текстов и время согласия
    /// (§ 356 Abs. 5 Nr. 2 BGB) копируются в заказ.
    /// </summary>
    public async Task<PackageOrder> CreateOrderAsync(Guid accountId, PackageDefinition package, string lang, string provider, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var order = new PackageOrder
        {
            Id = Guid.NewGuid(),
            AccountId = accountId,
            PackageCode = package.Code,
            Credits = package.Credits,
            PriceCents = package.PriceCents,
            Currency = offer.Currency,
            VatPercent = offer.VatPercent,
            PaymentProvider = provider,
            Language = lang,
            TermsVersion = offer.TermsVersion,
            CreatedAt = now,
            WaiverAcceptedAt = now,
            Status = PackageOrderStatus.Pending,
        };
        db.PackageOrders.Add(order);
        await db.SaveChangesAsync(ct);
        return order;
    }

    public Task<PackageOrder?> FindOrderAsync(Guid orderId, Guid accountId, CancellationToken ct) =>
        db.PackageOrders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == orderId && o.AccountId == accountId, ct);

    /// <summary>
    /// Оплата пришла (тестовый банк или, позже, уведомление платёжного сервиса). Повторное уведомление ничего не меняет:
    /// консультации начисляются один раз, номер квитанции — один.
    /// </summary>
    public async Task<PackageOrder?> CompletePaymentAsync(Guid orderId, string reference, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var order = await db.PackageOrders.FromSql($"""SELECT * FROM "PackageOrders" WHERE "Id" = {orderId} FOR UPDATE""").FirstOrDefaultAsync(ct);
        if (order is null) return null;
        if (order.Status != PackageOrderStatus.Pending) return order;

        var now = time.GetUtcNow();
        order.Status = PackageOrderStatus.Paid;
        order.PaidAt = now;
        order.PaymentReference = reference;
        order.ReceiptNumber = await NextReceiptNumberAsync(ct);
        db.CreditEntries.Add(new CreditEntry
        {
            AccountId = order.AccountId, Kind = CreditEntryKind.Purchase, Credits = order.Credits, OrderId = order.Id, CreatedAt = now,
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return order;
    }

    /// <summary>Оплата отменена до списания денег.</summary>
    public async Task CancelOrderAsync(Guid orderId, Guid accountId, CancellationToken ct) =>
        await db.PackageOrders.Where(o => o.Id == orderId && o.AccountId == accountId && o.Status == PackageOrderStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, PackageOrderStatus.Cancelled), ct);

    /// <summary>Идёт ли ещё срок отзыва (§ 355 Abs. 2 BGB: с заключения договора — нажатия кнопки заказа).</summary>
    public bool CanWithdraw(PackageOrder order) =>
        order.Status == PackageOrderStatus.Paid && time.GetUtcNow() < order.CreatedAt.AddDays(offer.WithdrawalDays);

    /// <summary>
    /// Отзыв через «Vertrag widerrufen» → «Widerruf bestätigen» (§ 356a BGB): неиспользованные консультации пакета
    /// снимаются, к возврату — их доля цены. Как считать возврат за уже полученные ответы (§ 357a BGB) — вопрос к юристу.
    /// </summary>
    public async Task<WithdrawalResult?> WithdrawAsync(Guid orderId, Guid accountId, string name, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await LockAccountAsync(accountId, ct)) return null;
        var order = await db.PackageOrders.FirstOrDefaultAsync(o => o.Id == orderId && o.AccountId == accountId, ct);
        if (order is null || !CanWithdraw(order)) return null;

        var entries = await db.CreditEntries.AsNoTracking().Where(e => e.AccountId == accountId).OrderBy(e => e.Id).ToListAsync(ct);
        var unused = UnusedCredits(entries, order.Id);
        // Пакет использован целиком, согласие на начало до конца срока дано — право отзыва погасло (§ 356 Abs. 5 Nr. 2 BGB)
        if (unused == 0 && order.WaiverAcceptedAt is not null) return null;
        var refund = order.Credits == 0 ? 0 : (int)Math.Round(order.PriceCents * (decimal)unused / order.Credits, MidpointRounding.AwayFromZero);

        var now = time.GetUtcNow();
        order.Status = PackageOrderStatus.Withdrawn;
        order.WithdrawnAt = now;
        order.WithdrawalName = name.Length > 200 ? name[..200] : name;
        order.RefundCents = refund;
        if (unused > 0)
            db.CreditEntries.Add(new CreditEntry { AccountId = accountId, Kind = CreditEntryKind.Withdrawal, Credits = -unused, OrderId = order.Id, CreatedAt = now });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new WithdrawalResult(order, unused, refund);
    }

    /// <summary>
    /// Сколько консультаций заказа ещё не использовано. Списания расходуют начисления по порядку (сначала бесплатные и
    /// старые пакеты); возврат списания отменяет его.
    /// </summary>
    public static int UnusedCredits(IReadOnlyList<CreditEntry> entries, Guid orderId)
    {
        var used = -entries.Where(e => e.Kind is CreditEntryKind.Consumption or CreditEntryKind.Refund).Sum(e => e.Credits);
        foreach (var grant in entries.Where(e => e.Kind is CreditEntryKind.FreeGrant or CreditEntryKind.Purchase).OrderBy(e => e.CreatedAt).ThenBy(e => e.Id))
        {
            // У отозванного пакета осталась только использованная до отзыва часть (запись отзыва — минус неиспользованные)
            var withdrawn = grant.OrderId is { } id
                ? entries.Where(e => e.Kind == CreditEntryKind.Withdrawal && e.OrderId == id).Sum(e => e.Credits) : 0;
            var available = grant.Credits + withdrawn;
            var taken = Math.Clamp(used, 0, available);
            used -= taken;
            if (grant.OrderId == orderId) return grant.Credits - taken;
        }
        return 0;
    }

    /// <summary>Заказы, которые ещё можно отозвать: срок идёт и пакет использован не целиком.</summary>
    public async Task<List<PackageOrder>> WithdrawableOrdersAsync(Guid accountId, CancellationToken ct)
    {
        var orders = (await OrdersAsync(accountId, ct)).Where(CanWithdraw).ToList();
        if (orders.Count == 0) return orders;
        var entries = await db.CreditEntries.AsNoTracking().Where(e => e.AccountId == accountId).OrderBy(e => e.Id).ToListAsync(ct);
        return orders.Where(o => UnusedCredits(entries, o.Id) > 0 || o.WaiverAcceptedAt is null).ToList();
    }

    public Task<List<CreditEntry>> HistoryAsync(Guid accountId, CancellationToken ct) =>
        db.CreditEntries.AsNoTracking().Where(e => e.AccountId == accountId).OrderByDescending(e => e.Id).Take(200).ToListAsync(ct);

    public Task<List<PackageOrder>> OrdersAsync(Guid accountId, CancellationToken ct) =>
        db.PackageOrders.AsNoTracking().Where(o => o.AccountId == accountId && o.Status != PackageOrderStatus.Cancelled)
            .OrderByDescending(o => o.CreatedAt).ToListAsync(ct);

    /// <summary>
    /// Удаление аккаунта: e-mail стирается, ссылки для входа удаляются; журнал и заказы остаются без адреса (сроки
    /// хранения — вопрос к налоговому консультанту).
    /// </summary>
    public async Task DeleteAccountAsync(Guid accountId, CancellationToken ct)
    {
        // Одной транзакцией: адрес, ссылки входа и «дела» — всё или ничего (проверка безопасности 08.11.2026)
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var account = await db.Users.FirstOrDefaultAsync(a => a.Id == accountId && a.DeletedAt == null, ct);
        if (account is null) return;
        // Копии cookie входа больше не действуют; e-mail и данные входа стираются, строка остаётся для журнала и квитанций
        var email = account.Email;
        account.SecurityStamp = Guid.NewGuid().ToString("N");
        account.Email = null;
        account.NormalizedEmail = null;
        account.UserName = $"deleted-{account.Id:N}";
        account.NormalizedUserName = account.UserName.ToUpperInvariant();
        account.PasswordHash = null;
        account.EmailConfirmed = false;
        account.TwoFactorEnabled = false;
        account.DeletedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);
        if (email is not null) await db.LoginTokens.Where(t => t.Email == email).ExecuteDeleteAsync(ct);
        await db.UserTokens.Where(t => t.UserId == accountId).ExecuteDeleteAsync(ct);
        await db.UserLogins.Where(t => t.UserId == accountId).ExecuteDeleteAsync(ct);
        await db.UserClaims.Where(t => t.UserId == accountId).ExecuteDeleteAsync(ct);
        await db.UserPasskeys.Where(t => t.UserId == accountId).ExecuteDeleteAsync(ct);
        // «Дела» с вопросами и ответами — тоже сразу (Q28)
        await db.ConsultationCases.Where(c => c.AccountId == accountId).ExecuteDeleteAsync(ct);
        await tx.CommitAsync(ct);
    }

    /// <summary>«Выйти»: все копии cookie входа (на всех устройствах) перестают действовать.</summary>
    public Task EndSessionsAsync(Guid accountId, CancellationToken ct) =>
        db.Users.Where(a => a.Id == accountId).ExecuteUpdateAsync(s => s.SetProperty(a => a.SecurityStamp, Guid.NewGuid().ToString("N")), ct);

    private async Task<bool> LockAccountAsync(Guid accountId, CancellationToken ct) =>
        await db.Users.FromSql($"""SELECT * FROM "CustomerAccounts" WHERE "Id" = {accountId} AND "DeletedAt" IS NULL FOR UPDATE""")
            .AnyAsync(ct);

    private async Task<int> NextReceiptNumberAsync(CancellationToken ct) =>
        await db.Database.SqlQueryRaw<int>($"""SELECT nextval('"{PackageOrderConfiguration.ReceiptSequence}"')::int AS "Value" """).SingleAsync(ct);
}
