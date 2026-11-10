using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using GesetzPortal.Infrastructure.Accounts;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Web.Accounts;

/// <summary>
/// «Скачать мои данные» (D73; Art. 15 и 20 DSGVO): всё, что хранится об аккаунте, одним файлом JSON — данные аккаунта,
/// способы входа (без секретов: ни хеша пароля, ни ключа приложения, ни резервных кодов, ни ключей passkeys), дела с
/// вопросами и ответами, заказы, движение остатка, смены e-mail за последние 7 дней.
/// </summary>
public sealed class AccountDataExport(GesetzPortalDbContext db, UserManager<AccountUser> users, TimeProvider time)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        // Буквы всех алфавитов — как есть, файл читается и без программ
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    public async Task<byte[]> CreateAsync(AccountUser user, CancellationToken ct)
    {
        var passkeys = await users.GetPasskeysAsync(user);
        var cases = await db.ConsultationCases.AsNoTracking().Where(c => c.AccountId == user.Id).Include(c => c.Entries)
            .OrderBy(c => c.Number).ToListAsync(ct);
        var orders = await db.PackageOrders.AsNoTracking().Where(o => o.AccountId == user.Id).OrderBy(o => o.CreatedAt).ToListAsync(ct);
        var entries = await db.CreditEntries.AsNoTracking().Where(e => e.AccountId == user.Id).OrderBy(e => e.Id).ToListAsync(ct);
        var emailChanges = await db.AccountEmailChanges.AsNoTracking().Where(c => c.UserId == user.Id).OrderBy(c => c.ChangedAt).ToListAsync(ct);

        var data = new
        {
            about = "GesetzPortal – Auskunft nach Art. 15 und Datenübertragbarkeit nach Art. 20 DSGVO",
            exportedAt = time.GetUtcNow(),
            account = new
            {
                id = user.Id,
                email = user.Email,
                emailConfirmed = user.EmailConfirmed,
                registeredAt = user.CreatedAt,
                language = user.Language,
                passwordSet = user.PasswordHash is not null,
                twoFactorEnabled = user.TwoFactorEnabled,
                passkeys = passkeys.Select(p => new { name = p.Name, addedAt = p.CreatedAt }),
            },
            cases = cases.Select(c => new
            {
                number = c.Number,
                title = c.Title,
                language = c.Language,
                createdAt = c.CreatedAt,
                lastActivityAt = c.LastActivityAt,
                entries = c.Entries.OrderBy(e => e.Position).Select(e => new
                {
                    position = e.Position,
                    createdAt = e.CreatedAt,
                    question = e.Question,
                    status = e.Status,
                    answer = e.AnswerText,
                    norms = JsonDocument.Parse(e.NormsJson).RootElement,
                    citations = JsonDocument.Parse(e.CitationsJson).RootElement,
                    model = e.Model,
                    charged = e.Charged,
                }),
            }),
            orders = orders.Select(o => new
            {
                id = o.Id, package = o.PackageCode, credits = o.Credits, priceCents = o.PriceCents, currency = o.Currency,
                vatPercent = o.VatPercent, status = o.Status.ToString(), createdAt = o.CreatedAt, paidAt = o.PaidAt,
                receiptNumber = o.ReceiptNumber, paymentProvider = o.PaymentProvider, termsVersion = o.TermsVersion,
                withdrawnAt = o.WithdrawnAt, withdrawalName = o.WithdrawalName, refundCents = o.RefundCents,
            }),
            creditJournal = entries.Select(e => new { kind = e.Kind.ToString(), credits = e.Credits, orderId = e.OrderId, note = e.Note, createdAt = e.CreatedAt }),
            emailChanges = emailChanges.Select(c => new { from = c.OldEmail, to = c.NewEmail, changedAt = c.ChangedAt, revertedAt = c.RevertedAt }),
        };
        return JsonSerializer.SerializeToUtf8Bytes(data, Json);
    }
}
