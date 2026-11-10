using Microsoft.AspNetCore.Identity;

namespace GesetzPortal.Infrastructure.Accounts;

/// <summary>
/// Аккаунт (D73, 10.11.2026) — пользователь ASP.NET Core Identity. Таблица прежняя — «CustomerAccounts»: дела, заказы и
/// журнал консультаций остаются привязаны к тем же номерам. Хранится только нужное для входа: e-mail, хеш пароля,
/// «печать безопасности», блокировка, двухфакторный вход; телефон, имя и адрес не используются.
/// </summary>
public sealed class AccountUser : IdentityUser<Guid>
{
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Аккаунт удалён: e-mail и данные входа стёрты, строка осталась для журнала и квитанций.</summary>
    public DateTimeOffset? DeletedAt { get; set; }

    /// <summary>Язык писем и сайта после входа ("ru"): при регистрации — язык страницы, меняется в аккаунте.</summary>
    public string Language { get; set; } = "de";
}
