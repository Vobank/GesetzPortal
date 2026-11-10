using GesetzPortal.Core.Packages;
using GesetzPortal.Infrastructure.Packages;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Tests.Translation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace GesetzPortal.Tests.Packages;

/// <summary>Платные пакеты (шаг h, 07.11.2026): предложение из packages.json и учёт консультаций.</summary>
public class PackageOfferTests
{
    private static readonly PackageOffer Offer = PackageOffer.Load();

    [Fact]
    public void Every_text_exists_in_german_and_russian()
    {
        var de = Offer.Texts["de"].Keys.ToHashSet();
        Assert.Equal(de, Offer.Texts["ru"].Keys.ToHashSet());
        foreach (var p in Offer.Packages) Assert.Contains($"packageName_{p.Code}", de);
        foreach (var kind in Enum.GetNames<CreditEntryKind>()) Assert.Contains($"kind_{kind}", de);
        foreach (var status in Enum.GetNames<PackageOrderStatus>()) Assert.Contains($"status_{status}", de);
        Assert.All(Offer.Texts.Values.SelectMany(t => t.Values), v => Assert.False(string.IsNullOrWhiteSpace(v)));
    }

    // Задание 08.11.2026 (g): короткие тексты — на 10 языков (не проверено); юридические остаются немецкими
    private static readonly string[] LegalGermanOnly = ["withdrawalInfo", "waiver", "waiverRequired", "withdrawDone"];

    [Fact]
    public void Other_languages_translate_short_texts_keep_placeholders_and_leave_legal_texts_german()
    {
        var de = Offer.Texts["de"];
        foreach (var (lang, texts) in Offer.Texts.Where(t => t.Key is not ("de" or "ru")))
        {
            Assert.All(texts.Keys, k => Assert.True(de.ContainsKey(k), $"{lang}: лишний ключ {k}"));
            Assert.All(LegalGermanOnly, k => Assert.False(texts.ContainsKey(k), $"{lang}: юридический текст {k} переведён"));
            Assert.Equal(de.Count - LegalGermanOnly.Length, texts.Count);
            foreach (var (key, value) in texts)
            {
                var placeholders = System.Text.RegularExpressions.Regex.Matches(de[key], @"\{\d\}|\[[A-Za-z-]+\]").Select(m => m.Value).Order();
                Assert.Equal(placeholders, System.Text.RegularExpressions.Regex.Matches(value, @"\{\d\}|\[[A-Za-z-]+\]").Select(m => m.Value).Order());
            }
            Assert.Contains("zahlungspflichtig bestellen", texts["orderButton"]);
            Assert.StartsWith("Vertrag widerrufen", texts["withdrawButton"]);
            Assert.StartsWith("Widerruf bestätigen", texts["withdrawConfirm"]);
            Assert.Equal("de", Offer.TextLanguage(lang, "withdrawalInfo"));
            Assert.Equal(lang, Offer.TextLanguage(lang, "orderButton"));
        }
    }

    [Fact]
    public void Button_texts_follow_the_wording_of_the_law()
    {
        // § 312j Abs. 3 BGB: «zahlungspflichtig bestellen»; § 356a Abs. 1 и 3 BGB: «Vertrag widerrufen», «Widerruf bestätigen»
        Assert.Equal("zahlungspflichtig bestellen", Offer.Text("de", "orderButton"), ignoreCase: true);
        Assert.Contains("zahlungspflichtig bestellen", Offer.Text("ru", "orderButton"));
        Assert.Equal("Vertrag widerrufen", Offer.Text("de", "withdrawButton"));
        Assert.Equal("Widerruf bestätigen", Offer.Text("de", "withdrawConfirm"));
        Assert.StartsWith("Vertrag widerrufen", Offer.Text("ru", "withdrawButton"));
    }

    [Fact]
    public void Offer_is_a_draft_with_placeholders_and_sane_prices()
    {
        Assert.Contains("entwurf", Offer.TermsVersion);
        Assert.Contains("[Name]", Offer.Text("de", "withdrawalInfo"));
        Assert.Contains("[Anschrift]", Offer.Text("de", "receiptSeller"));
        Assert.NotEmpty(Offer.Packages);
        Assert.All(Offer.Packages, p => Assert.True(p.Credits > 0 && p.PriceCents > 0));
        Assert.Equal(Offer.Packages.Count, Offer.Packages.Select(p => p.Code).Distinct().Count());
        Assert.Equal(14, Offer.WithdrawalDays);
    }

    [Fact]
    public void Other_languages_keep_legal_texts_german_and_money_is_formatted()
    {
        // 08.11.2026: короткие тексты переведены (не проверено), юридические — по-немецки; языка без текстов нет
        Assert.Contains("zahlungspflichtig bestellen", Offer.Text("uk", "orderButton"));
        Assert.Equal(Offer.Text("de", "withdrawalInfo"), Offer.Text("uk", "withdrawalInfo"));
        Assert.Equal("tr", Offer.TextLanguage("tr"));
        Assert.Equal("de", Offer.TextLanguage("xx"));
        Assert.Equal("4,99 €", Offer.Money(499, "de"));
        Assert.Equal("Ответов: 5", Offer.Text("ru", "credits", 5));
    }

    [Fact]
    public void Vat_is_taken_out_of_the_gross_price()
    {
        Assert.Equal(80, PackageOffer.VatPart(499, 19));   // 4,99 € = 4,19 € + 0,80 € НДС
        Assert.Equal(479, PackageOffer.VatPart(2999, 19));
        Assert.Equal(0, PackageOffer.VatPart(499, 0));
    }

    [Theory]
    [InlineData(" Anna@Example.DE ", "anna@example.de")]
    [InlineData("anna", null)]
    [InlineData("anna@localhost", null)]
    [InlineData("a b@example.de", null)]
    [InlineData("Anna <anna@example.de>", null)]
    [InlineData("", null)]
    public void Email_is_normalized_or_rejected(string input, string? expected) =>
        Assert.Equal(expected, CreditLedger.NormalizeEmail(input));

    [Fact]
    public void Unused_credits_are_counted_in_order_free_first()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var t = new DateTimeOffset(2026, 11, 7, 10, 0, 0, TimeSpan.Zero);
        var id = 0L;
        CreditEntry E(CreditEntryKind kind, int credits, Guid? order = null) =>
            new() { Id = ++id, Kind = kind, Credits = credits, OrderId = order, CreatedAt = t.AddMinutes(id) };

        // 3 бесплатных, пакет A на 5, 4 ответа (один возвращён — нет ответа): использовано 3 → всё из бесплатных
        var entries = new List<CreditEntry>
        {
            E(CreditEntryKind.FreeGrant, 3), E(CreditEntryKind.Purchase, 5, a),
            E(CreditEntryKind.Consumption, -1), E(CreditEntryKind.Consumption, -1), E(CreditEntryKind.Consumption, -1),
            E(CreditEntryKind.Consumption, -1), E(CreditEntryKind.Refund, 1),
        };
        Assert.Equal(5, CreditLedger.UnusedCredits(entries, a));

        // Ещё 2 ответа → 2 из пакета A; пакет B на 5 не тронут
        entries.AddRange([E(CreditEntryKind.Consumption, -1), E(CreditEntryKind.Consumption, -1), E(CreditEntryKind.Purchase, 5, b)]);
        Assert.Equal(3, CreditLedger.UnusedCredits(entries, a));
        Assert.Equal(5, CreditLedger.UnusedCredits(entries, b));

        // A отозван (сняты 3 неиспользованных); следующий ответ — уже из B
        entries.AddRange([E(CreditEntryKind.Withdrawal, -3, a), E(CreditEntryKind.Consumption, -1)]);
        Assert.Equal(4, CreditLedger.UnusedCredits(entries, b));
    }
}

/// <summary>
/// Пример ответа на странице пакетов — «витрина» (решение владельца 08.11.2026): полный и одинаковый на ru и de —
/// те же разделы, тот же срок, те же ссылки на нормы, есть обязанность сообщить о недостатке (§ 536c BGB).
/// </summary>
public class AnswerExamplesTests
{
    private static readonly System.Text.RegularExpressions.Regex Cite = new(@"§ \d+[a-z]?(?: Abs\. \d+[a-z]?)?(?: Satz \d+)?(?: und \d+)? BGB");

    [Fact]
    public void Russian_and_German_examples_are_the_same_answer()
    {
        var examples = AnswerExamples.Load();
        var ru = examples.For("ru");
        var de = examples.For("de");
        Assert.Equal(ru.Id, de.Id);
        Assert.Equal(ru.Norms, de.Norms);
        var sru = GesetzPortal.Ai.Consultation.AnswerParser.Split(ru.Answer);
        var sde = GesetzPortal.Ai.Consultation.AnswerParser.Split(de.Answer);
        Assert.NotNull(sru.Understood); Assert.NotNull(sde.Understood);
        Assert.Equal(sru.Reasoning.Count, sde.Reasoning.Count);
        Assert.Equal(Cite.Matches(sru.Frist!).Select(m => m.Value), Cite.Matches(sde.Frist!).Select(m => m.Value));
        Assert.Equal(Cite.Matches(ru.Answer).Select(m => m.Value).ToList(), Cite.Matches(de.Answer).Select(m => m.Value).ToList());
        Assert.Contains("§ 536c Abs. 1", ru.Answer);
        Assert.Contains("§ 536c Abs. 2 BGB", de.Answer);
        // Остальные языки показывают немецкий пример
        Assert.Same(de, examples.For("uk"));
    }
}

/// <summary>Учёт консультаций на настоящем PostgreSQL (временная база, удаляется после теста).</summary>
public class CreditLedgerDbTests
{
    private sealed class ManualTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [DbFact]
    public async Task Sign_in_consume_pay_withdraw_and_delete()
    {
        await WithTempDatabaseAsync(async options =>
        {
            var offer = PackageOffer.Load();
            var time = new ManualTime(new DateTimeOffset(2026, 11, 7, 20, 0, 0, TimeSpan.Zero));
            CreditLedger Ledger(GesetzPortalDbContext db) => new(db, offer, time);
            var ct = CancellationToken.None;

            // Вход по ссылке: одноразовая, хранится только хеш
            string token;
            await using (var db = new GesetzPortalDbContext(options))
            {
                var links = new LoginLinks(db, offer, time);
                token = (await links.CreateAsync("anna@example.de", ct))!;
                Assert.False(await db.LoginTokens.AnyAsync(t => t.TokenHash == token));
                Assert.True(await links.IsValidAsync(token, ct));
                Assert.Equal("anna@example.de", await links.RedeemAsync(token, ct));
                Assert.Null(await links.RedeemAsync(token, ct));
                Assert.Null(await links.RedeemAsync("чужой", ct));
            }

            // Первый вход — бесплатные консультации; второй — тот же аккаунт без новых
            Guid account;
            await using (var db = new GesetzPortalDbContext(options))
            {
                account = (await Ledger(db).SignInAsync("anna@example.de", ct)).Id;
                Assert.Equal(account, (await Ledger(db).SignInAsync("anna@example.de", ct)).Id);
                Assert.Equal(offer.FreeCreditsOnSignup, await Ledger(db).BalanceAsync(account, ct));
            }

            // Списание до нуля; возврат, если ответа не было
            await using (var db = new GesetzPortalDbContext(options))
            {
                var ledger = Ledger(db);
                var first = await ledger.TryConsumeAsync(account, ct);
                Assert.NotNull(first);
                await ledger.RefundAsync(account, first!.Value, "NoBasis", ct);
                for (var i = 0; i < offer.FreeCreditsOnSignup; i++) Assert.NotNull(await ledger.TryConsumeAsync(account, ct));
                Assert.Null(await ledger.TryConsumeAsync(account, ct));
                Assert.Equal(0, await ledger.BalanceAsync(account, ct));
            }

            // Две вкладки одновременно при остатке 1 — ответ получит только одна
            var package = offer.Packages[0];
            PackageOrder order;
            await using (var db = new GesetzPortalDbContext(options))
            {
                order = await Ledger(db).CreateOrderAsync(account, package, "ru", TestPaymentProvider.ProviderName, ct);
                Assert.Equal(offer.TermsVersion, order.TermsVersion);
                Assert.NotNull(order.WaiverAcceptedAt);
            }
            await using (var db = new GesetzPortalDbContext(options))
            {
                var paid = await Ledger(db).CompletePaymentAsync(order.Id, "test-1", ct);
                Assert.Equal(PackageOrderStatus.Paid, paid!.Status);
                Assert.NotNull(paid.ReceiptNumber);
            }
            await using (var db = new GesetzPortalDbContext(options))
            {
                // Повторное уведомление об оплате — ничего не начисляет и номер квитанции не меняет
                var again = await Ledger(db).CompletePaymentAsync(order.Id, "test-1", ct);
                Assert.Equal(package.Credits, await Ledger(db).BalanceAsync(account, ct));
                Assert.Equal(1, await db.CreditEntries.CountAsync(e => e.Kind == CreditEntryKind.Purchase));
                order = again!;
            }
            for (var i = 0; i < package.Credits - 1; i++)
                await using (var db = new GesetzPortalDbContext(options)) await Ledger(db).TryConsumeAsync(account, ct);
            var parallel = await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
            {
                await using var db = new GesetzPortalDbContext(options);
                return await Ledger(db).TryConsumeAsync(account, ct);
            }));
            Assert.Single(parallel, r => r is not null);

            // Второй пакет: отзыв через 2 дня, 1 ответ использован → возврат 4/5 цены; через 15 дней отзыв уже нельзя
            PackageOrder second;
            await using (var db = new GesetzPortalDbContext(options))
            {
                second = await Ledger(db).CreateOrderAsync(account, package, "de", TestPaymentProvider.ProviderName, ct);
                second = (await Ledger(db).CompletePaymentAsync(second.Id, "test-2", ct))!;
                Assert.Equal(order.ReceiptNumber + 1, second.ReceiptNumber);
                await Ledger(db).TryConsumeAsync(account, ct);
            }
            time.Now = time.Now.AddDays(2);
            await using (var db = new GesetzPortalDbContext(options))
            {
                // Первый пакет использован целиком (с согласием) — право отзыва погасло, хотя срок ещё идёт
                Assert.Null(await Ledger(db).WithdrawAsync(order.Id, account, "Anna", ct));
                Assert.Equal([second.Id], (await Ledger(db).WithdrawableOrdersAsync(account, ct)).Select(o => o.Id));
            }
            await using (var db = new GesetzPortalDbContext(options))
            {
                var result = await Ledger(db).WithdrawAsync(second.Id, account, "Anna Muster", ct);
                Assert.NotNull(result);
                Assert.Equal(package.Credits - 1, result!.UnusedCredits);
                Assert.Equal((int)Math.Round(package.PriceCents * (package.Credits - 1m) / package.Credits), result.RefundCents);
                Assert.Equal(PackageOrderStatus.Withdrawn, result.Order.Status);
                Assert.Equal(0, await Ledger(db).BalanceAsync(account, ct));
                Assert.Null(await Ledger(db).WithdrawAsync(second.Id, account, "Anna Muster", ct)); // второй раз — нет
            }

            // Удаление: e-mail стёрт, ссылки для входа удалены, заказы и журнал остались
            await using (var db = new GesetzPortalDbContext(options))
            {
                await Ledger(db).DeleteAccountAsync(account, ct);
                Assert.Null(await Ledger(db).FindAsync(account, ct));
                Assert.Null((await db.Users.SingleAsync(a => a.Id == account)).Email);
                Assert.False(await db.LoginTokens.AnyAsync());
                Assert.Equal(2, await db.PackageOrders.CountAsync());
                // Тот же адрес снова — новый аккаунт
                Assert.NotEqual(account, (await Ledger(db).SignInAsync("anna@example.de", ct)).Id);
            }
        });
    }

    // Общий месячный потолок бесплатных (Q4, вариант 3; 08.11.2026): месяц — по Берлину
    [DbFact]
    public async Task Free_answers_stop_at_the_monthly_cap_and_return_next_month_in_Berlin()
    {
        await WithTempDatabaseAsync(async options =>
        {
            var loaded = PackageOffer.Load();
            var offer = new PackageOffer
            {
                TermsVersion = loaded.TermsVersion, Currency = loaded.Currency, VatPercent = loaded.VatPercent,
                FreeCreditsOnSignup = 3, FreeCreditsMonthlyCap = 6, Packages = loaded.Packages, Texts = loaded.Texts,
            };
            // 30.11.2026, 23:30 по Берлину (UTC+1) — ещё ноябрь
            var time = new ManualTime(new DateTimeOffset(2026, 11, 30, 22, 30, 0, TimeSpan.Zero));
            var ct = CancellationToken.None;
            async Task<int> SignIn(string email)
            {
                await using var db = new GesetzPortalDbContext(options);
                var ledger = new CreditLedger(db, offer, time);
                return await ledger.BalanceAsync((await ledger.SignInAsync(email, ct)).Id, ct);
            }
            async Task<bool> Available()
            {
                await using var db = new GesetzPortalDbContext(options);
                return await new CreditLedger(db, offer, time).FreeAvailableAsync(ct);
            }

            Assert.Equal(3, await SignIn("a@example.de"));
            Assert.Equal(3, await SignIn("b@example.de"));
            Assert.False(await Available());
            Assert.Equal(0, await SignIn("c@example.de"));          // потолок 6 достигнут — без бесплатных

            time.Now = new DateTimeOffset(2026, 11, 30, 23, 30, 0, TimeSpan.Zero); // 01.12.2026, 00:30 в Берлине
            Assert.True(await Available());
            Assert.Equal(3, await SignIn("d@example.de"));
            Assert.Equal(0, await SignIn("c@example.de"));          // уже есть аккаунт — новых бесплатных нет
        });
    }

    [DbFact]
    public async Task Login_links_are_limited_per_hour_and_expire()
    {
        await WithTempDatabaseAsync(async options =>
        {
            var offer = PackageOffer.Load();
            var time = new ManualTime(new DateTimeOffset(2026, 11, 7, 20, 0, 0, TimeSpan.Zero));
            await using var db = new GesetzPortalDbContext(options);
            var links = new LoginLinks(db, offer, time);
            var tokens = new List<string?>();
            for (var i = 0; i < LoginLinks.MaxLinksPerHour + 1; i++) tokens.Add(await links.CreateAsync("bob@example.de", CancellationToken.None));
            Assert.Null(tokens[^1]);
            time.Now = time.Now.AddMinutes(offer.LoginLinkMinutes + 1);
            Assert.Null(await links.RedeemAsync(tokens[0]!, CancellationToken.None));
        });
    }

    // Проверка безопасности 08.11.2026 (D67): бесплатные — один раз на адрес; «Выйти» и удаление гасят все копии cookie
    [DbFact]
    public async Task Free_answers_once_per_address_and_sign_out_ends_all_sessions()
    {
        await WithTempDatabaseAsync(async options =>
        {
            var offer = PackageOffer.Load();
            var time = new ManualTime(new DateTimeOffset(2026, 11, 8, 12, 0, 0, TimeSpan.Zero));
            var ct = CancellationToken.None;
            CreditLedger Ledger(GesetzPortalDbContext db) => new(db, offer, time);

            // Ссылка показывает, для какого адреса она, и при этом не тратится
            await using (var db = new GesetzPortalDbContext(options))
            {
                var links = new LoginLinks(db, offer, time);
                var token = (await links.CreateAsync("anna@example.de", ct))!;
                Assert.Equal("anna@example.de", await links.EmailForAsync(token, ct));
                Assert.Equal("anna@example.de", await links.RedeemAsync(token, ct));
                Assert.Null(await links.EmailForAsync(token, ct));
            }

            Guid first;
            await using (var db = new GesetzPortalDbContext(options))
            {
                first = (await Ledger(db).SignInAsync("anna@example.de", ct)).Id;
                Assert.Equal(offer.FreeCreditsOnSignup, await Ledger(db).BalanceAsync(first, ct));
                // В базе — только хеш адреса
                Assert.Equal(CreditLedger.EmailHash("anna@example.de"), (await db.FreeGrantClaims.SingleAsync()).EmailHash);
            }

            // «+метка» и другой регистр — тот же адрес для бесплатных
            await using (var db = new GesetzPortalDbContext(options))
            {
                var tagged = (await Ledger(db).SignInAsync("Anna+2@example.de", ct)).Id;
                Assert.NotEqual(first, tagged);
                Assert.Equal(0, await Ledger(db).BalanceAsync(tagged, ct));
            }

            // Cookie входа: действует, пока версия входа совпадает
            var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection()
                .AddSingleton<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>(new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider())
                .BuildServiceProvider();
            Microsoft.AspNetCore.Http.DefaultHttpContext WithCookie(string? value)
            {
                var context = new Microsoft.AspNetCore.Http.DefaultHttpContext { RequestServices = services };
                if (value is not null) context.Request.Headers.Cookie = $"{GesetzPortal.Web.Packages.AccountSession.Cookie}={value}";
                return context;
            }
            string cookie;
            await using (var db = new GesetzPortalDbContext(options))
            {
                var signIn = WithCookie(null);
                GesetzPortal.Web.Packages.AccountSession.SignIn(signIn, (await Ledger(db).FindAsync(first, ct))!);
                var header = signIn.Response.Headers.SetCookie.ToString();
                cookie = header[(header.IndexOf('=') + 1)..header.IndexOf(';')];
                Assert.Equal(first, (await GesetzPortal.Web.Packages.AccountSession.CurrentAsync(WithCookie(cookie), Ledger(db), ct))?.Id);
                Assert.Null(await GesetzPortal.Web.Packages.AccountSession.CurrentAsync(WithCookie("поддельная"), Ledger(db), ct));
            }
            // «Выйти» на одном устройстве — копия cookie на другом больше не действует
            await using (var db = new GesetzPortalDbContext(options))
            {
                await Ledger(db).EndSessionsAsync(first, ct);
                Assert.Null(await GesetzPortal.Web.Packages.AccountSession.CurrentAsync(WithCookie(cookie), Ledger(db), ct));
            }

            // Удалить аккаунт и войти снова — новых бесплатных нет; удаление — целиком
            await using (var db = new GesetzPortalDbContext(options))
            {
                var stamp = (await db.Users.AsNoTracking().SingleAsync(a => a.Id == first)).SecurityStamp;
                await Ledger(db).DeleteAccountAsync(first, ct);
                var deleted = await db.Users.AsNoTracking().SingleAsync(a => a.Id == first);
                Assert.Null(deleted.Email);
                Assert.Null(deleted.NormalizedEmail);
                Assert.Null(deleted.PasswordHash);
                Assert.NotEqual(stamp, deleted.SecurityStamp);
            }
            await using (var db = new GesetzPortalDbContext(options))
            {
                var again = (await Ledger(db).SignInAsync("anna@example.de", ct)).Id;
                Assert.NotEqual(first, again);
                Assert.Equal(0, await Ledger(db).BalanceAsync(again, ct));
                // Другой человек — как обычно с бесплатными
                var other = (await Ledger(db).SignInAsync("bob@example.de", ct)).Id;
                Assert.Equal(offer.FreeCreditsOnSignup, await Ledger(db).BalanceAsync(other, ct));
            }
        });
    }

    internal static async Task WithTempDatabaseAsync(Func<DbContextOptions<GesetzPortalDbContext>, Task> test)
    {
        var server = Environment.GetEnvironmentVariable("GESETZPORTAL_DB")
            ?? "Host=localhost;Port=5432;Database=gesetzportal;Username=gesetzportal;Password=dev_password_change_me";
        var name = "gesetzportal_test_" + Guid.NewGuid().ToString("N")[..12];
        var admin = new NpgsqlConnectionStringBuilder(server) { Database = "postgres", Pooling = false }.ConnectionString;
        await Exec(admin, $"CREATE DATABASE {name}");
        try
        {
            var options = new DbContextOptionsBuilder<GesetzPortalDbContext>()
                .UseNpgsql(new NpgsqlConnectionStringBuilder(server) { Database = name, Pooling = false }.ConnectionString, o => o.UseVector())
                .Options;
            await using (var db = new GesetzPortalDbContext(options)) await db.Database.EnsureCreatedAsync();
            await test(options);
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await Exec(admin, $"DROP DATABASE IF EXISTS {name} WITH (FORCE)");
        }
    }

    private static async Task Exec(string connection, string sql)
    {
        await using var conn = new NpgsqlConnection(connection);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }
}
