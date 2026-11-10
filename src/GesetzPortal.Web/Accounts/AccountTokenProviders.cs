using GesetzPortal.Infrastructure.Accounts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace GesetzPortal.Web.Accounts;

/// <summary>Ссылки подтверждения адреса и смены e-mail — 24 часа (письмо «Подтвердите адрес»).</summary>
public sealed class ConfirmEmailTokenProvider(IDataProtectionProvider protector, IOptions<ConfirmEmailTokenProviderOptions> options,
    ILogger<DataProtectorTokenProvider<AccountUser>> logger) : DataProtectorTokenProvider<AccountUser>(protector, options, logger)
{
    public const string ProviderName = "GpConfirm";
}

public sealed class ConfirmEmailTokenProviderOptions : DataProtectionTokenProviderOptions
{
    public ConfirmEmailTokenProviderOptions()
    {
        Name = ConfirmEmailTokenProvider.ProviderName;
        TokenLifespan = TimeSpan.FromHours(24);
    }
}

/// <summary>
/// Ссылка «Задать новый пароль» — 1 час; срабатывает один раз: после смены пароля меняется «печать безопасности», и ссылка
/// перестаёт действовать.
/// </summary>
public sealed class ResetPasswordTokenProvider(IDataProtectionProvider protector, IOptions<ResetPasswordTokenProviderOptions> options,
    ILogger<DataProtectorTokenProvider<AccountUser>> logger) : DataProtectorTokenProvider<AccountUser>(protector, options, logger)
{
    public const string ProviderName = "GpReset";
}

public sealed class ResetPasswordTokenProviderOptions : DataProtectionTokenProviderOptions
{
    public ResetPasswordTokenProviderOptions()
    {
        Name = ResetPasswordTokenProvider.ProviderName;
        TokenLifespan = TimeSpan.FromHours(1);
    }
}

