using GesetzPortal.Infrastructure.Accounts;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;

namespace GesetzPortal.Web.Accounts;

/// <summary>Настройки аккаунтов (D73).</summary>
public sealed class AccountOptions
{
    public const string Section = "Accounts";

    /// <summary>
    /// Попытки входа, регистрации, сброса пароля и т. п. с одного адреса: сразу — не больше этого числа, дальше — одна в
    /// 30 секунд (до 120 в час). Проверки в браузере ставят больше.
    /// </summary>
    public int AttemptsBurst { get; set; } = 10;

    /// <summary>Писем на один адрес e-mail в час (все виды вместе) — чтобы сайтом нельзя было завалить чужой ящик.</summary>
    public int MailsPerAddressPerHour { get; set; } = 5;

    /// <summary>Домен для passkeys (WebAuthn RP ID): на сервере — домен сайта; пусто — адрес из запроса (у себя — localhost).</summary>
    public string? PasskeyDomain { get; set; }
}

/// <summary>
/// ASP.NET Core Identity (D73): аккаунт без ролей, вход cookie, подтверждение адреса обязательно, пароль от 10 знаков без
/// правил «заглавная + цифра», блокировка после 5 неудачных попыток на 15 минут, ссылки из писем — подписанные, со сроком.
/// </summary>
public static class AccountSetup
{
    /// <summary>Имя cookie входа (как у прежнего входа по ссылке — старые значения просто не подходят).</summary>
    public const string CookieName = "gp_konto";

    public static readonly TimeSpan RememberMe = TimeSpan.FromDays(30);

    public static void Add(WebApplicationBuilder builder, AccountOptions accounts)
    {
        var services = builder.Services;
        services.AddSingleton(accounts);
        services.AddIdentityCore<AccountUser>(o =>
            {
                o.User.RequireUniqueEmail = true;
                // Имя входа = e-mail: любые знаки адреса (по умолчанию Identity пускает только латиницу, цифры и «@.+-_»)
                o.User.AllowedUserNameCharacters = "";
                o.SignIn.RequireConfirmedEmail = true;
                o.Password.RequiredLength = AccountPasswordValidator.MinLength;
                o.Password.RequireDigit = false;
                o.Password.RequireLowercase = false;
                o.Password.RequireUppercase = false;
                o.Password.RequireNonAlphanumeric = false;
                o.Password.RequiredUniqueChars = 1;
                o.Lockout.AllowedForNewUsers = true;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                o.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
                o.Tokens.EmailConfirmationTokenProvider = ConfirmEmailTokenProvider.ProviderName;
                o.Tokens.ChangeEmailTokenProvider = ConfirmEmailTokenProvider.ProviderName;
                o.Tokens.PasswordResetTokenProvider = ResetPasswordTokenProvider.ProviderName;
            })
            .AddSignInManager()
            .AddEntityFrameworkStores<GesetzPortalDbContext>()
            .AddDefaultTokenProviders()
            .AddTokenProvider<ConfirmEmailTokenProvider>(ConfirmEmailTokenProvider.ProviderName)
            .AddTokenProvider<ResetPasswordTokenProvider>(ResetPasswordTokenProvider.ProviderName)
            .AddPasswordValidator<AccountPasswordValidator>();

        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies(cookies =>
        {
            cookies.ApplicationCookie?.Configure(o =>
            {
                o.Cookie.Name = CookieName;
                o.Cookie.HttpOnly = true;
                o.Cookie.SameSite = SameSiteMode.Lax;
                o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                o.Cookie.IsEssential = true;
                // «Запомнить меня» — 30 дней с продлением при посещении; без него — до закрытия браузера
                o.ExpireTimeSpan = RememberMe;
                o.SlidingExpiration = true;
                o.LoginPath = "/de/konto/anmelden";
                o.AccessDeniedPath = "/de/konto/anmelden";
            });
            cookies.TwoFactorRememberMeCookie?.Configure(o => { o.Cookie.Name = "gp_2fa_geraet"; o.Cookie.HttpOnly = true; o.Cookie.IsEssential = true; });
            cookies.TwoFactorUserIdCookie?.Configure(o => { o.Cookie.Name = "gp_2fa"; o.Cookie.HttpOnly = true; o.Cookie.IsEssential = true; });
            cookies.ExternalCookie?.Configure(o => { o.Cookie.Name = "gp_extern"; o.Cookie.HttpOnly = true; });
        });
        // Смена пароля, «Выйти везде», удаление: вход на других устройствах закрывается не позже чем через 5 минут
        // (личные страницы сверяют «печать безопасности» при каждом запросе — там сразу)
        services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(5));
        services.Configure<ConfirmEmailTokenProviderOptions>(_ => { });
        services.Configure<ResetPasswordTokenProviderOptions>(_ => { });

        // Passkeys (WebAuthn): подтверждение отпечатком, лицом или PIN обязательно; ключ хранится на устройстве («обнаруживаемый»)
        services.Configure<IdentityPasskeyOptions>(o =>
        {
            o.ServerDomain = accounts.PasskeyDomain is { Length: > 0 } domain ? domain : null;
            o.UserVerificationRequirement = "required";
            o.ResidentKeyRequirement = "required";
        });

        services.AddTransient<AccountStore>();
        services.AddSingleton<MailThrottle>();
        services.AddTransient<AccountMailer>();
        services.AddTransient<EmailChanges>();
        services.AddTransient<AccountDataExport>();
    }
}
