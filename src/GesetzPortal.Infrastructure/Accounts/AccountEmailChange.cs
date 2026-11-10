namespace GesetzPortal.Infrastructure.Accounts;

/// <summary>
/// Смена e-mail аккаунта (D73, решение владельца 10.11.2026): нужна для ссылки «Это был не я» в письме на прежний адрес —
/// она возвращает прежний адрес. Хранится 7 дней (столько действует ссылка), потом удаляется.
/// </summary>
public sealed class AccountEmailChange
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public required string OldEmail { get; set; }

    public required string NewEmail { get; set; }

    public DateTimeOffset ChangedAt { get; set; }

    /// <summary>Отменена по ссылке «Это был не я».</summary>
    public DateTimeOffset? RevertedAt { get; set; }
}
