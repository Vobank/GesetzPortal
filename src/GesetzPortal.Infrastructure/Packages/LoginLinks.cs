using System.Security.Cryptography;
using System.Text;
using GesetzPortal.Core.Packages;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Infrastructure.Packages;

/// <summary>
/// Вход без пароля по ссылке из письма (шаг h, 07.11.2026). В базе — только хеш кода из ссылки; ссылка одноразовая и
/// действует <see cref="PackageOffer.LoginLinkMinutes"/> минут. На один адрес — не больше 5 ссылок в час (чтобы сайтом
/// не засыпали чужой ящик письмами).
/// </summary>
public sealed class LoginLinks(GesetzPortalDbContext db, PackageOffer offer, TimeProvider time)
{
    public const int MaxLinksPerHour = 5;

    /// <summary>Новый код для ссылки; null — для этого адреса за час уже слишком много ссылок.</summary>
    public async Task<string?> CreateAsync(string email, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var recent = await db.LoginTokens.CountAsync(t => t.Email == email && t.CreatedAt > now.AddHours(-1), ct);
        if (recent >= MaxLinksPerHour) return null;

        // Старые использованные и просроченные ссылки больше не нужны
        await db.LoginTokens.Where(t => t.ExpiresAt < now.AddDays(-1)).ExecuteDeleteAsync(ct);

        var token = Base64Url(RandomNumberGenerator.GetBytes(32));
        db.LoginTokens.Add(new LoginToken
        {
            Email = email, TokenHash = Hash(token), CreatedAt = now, ExpiresAt = now.AddMinutes(offer.LoginLinkMinutes),
        });
        await db.SaveChangesAsync(ct);
        return token;
    }

    /// <summary>Действует ли ссылка (без использования — для страницы «Подтвердите вход»).</summary>
    public async Task<bool> IsValidAsync(string token, CancellationToken ct)
    {
        var hash = Hash(token);
        var now = time.GetUtcNow();
        return await db.LoginTokens.AnyAsync(t => t.TokenHash == hash && t.UsedAt == null && t.ExpiresAt > now, ct);
    }

    /// <summary>Для какого адреса действующая ссылка (null — неверна, устарела, использована). Ссылку не тратит.</summary>
    public async Task<string?> EmailForAsync(string token, CancellationToken ct)
    {
        var hash = Hash(token);
        var now = time.GetUtcNow();
        return await db.LoginTokens.Where(t => t.TokenHash == hash && t.UsedAt == null && t.ExpiresAt > now)
            .Select(t => t.Email).FirstOrDefaultAsync(ct);
    }

    /// <summary>Использовать ссылку: e-mail или null (неверна, устарела, уже использована).</summary>
    public async Task<string?> RedeemAsync(string token, CancellationToken ct)
    {
        var hash = Hash(token);
        var now = time.GetUtcNow();
        // Одним запросом: две одновременные попытки не войдут обе
        var used = await db.LoginTokens.Where(t => t.TokenHash == hash && t.UsedAt == null && t.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, now), ct);
        if (used == 0) return null;
        return await db.LoginTokens.Where(t => t.TokenHash == hash).Select(t => t.Email).FirstAsync(ct);
    }

    public static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
