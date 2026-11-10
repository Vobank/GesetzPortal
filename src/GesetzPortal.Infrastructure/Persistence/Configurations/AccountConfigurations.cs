using GesetzPortal.Infrastructure.Accounts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GesetzPortal.Infrastructure.Persistence.Configurations;

// Аккаунты на ASP.NET Core Identity (D73). Основные поля задаёт сам Identity (IdentityUserContext); здесь — имена таблиц и
// то, чем мы отличаемся от его настроек.

public sealed class AccountUserConfiguration : IEntityTypeConfiguration<AccountUser>
{
    public void Configure(EntityTypeBuilder<AccountUser> b)
    {
        b.ToTable("CustomerAccounts");
        b.Property(x => x.Language).HasMaxLength(10);
        // Длины, которые Identity задаёт только при своей настройке схемы (версии 2–3) — у нас всегда, чтобы модель базы была
        // одной и той же у сайта, импорта и проверок (тест AccountModelTests)
        b.Property(x => x.PhoneNumber).HasMaxLength(256);
        // Один живой аккаунт на адрес (у удалённых адреса нет — null в уникальном индексе не мешает)
        b.HasIndex(x => x.NormalizedEmail).HasDatabaseName("EmailIndex").IsUnique();
        // Неподтверждённые регистрации удаляются через 7 дней (решение владельца 10.11.2026) — поиск по дате
        b.HasIndex(x => new { x.EmailConfirmed, x.CreatedAt });
    }
}

/// <summary>Смены e-mail для ссылки «Это был не я» — 7 дней (D73).</summary>
public sealed class AccountEmailChangeConfiguration : IEntityTypeConfiguration<AccountEmailChange>
{
    public void Configure(EntityTypeBuilder<AccountEmailChange> b)
    {
        b.ToTable("AccountEmailChanges");
        b.Property(x => x.OldEmail).HasMaxLength(256);
        b.Property(x => x.NewEmail).HasMaxLength(256);
        b.HasOne<AccountUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => x.ChangedAt);
    }
}

public sealed class AccountClaimConfiguration : IEntityTypeConfiguration<IdentityUserClaim<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserClaim<Guid>> b) => b.ToTable("AccountClaims");
}

/// <summary>Вход через Google / Apple — место предусмотрено (D73), таблица пока пустая.</summary>
public sealed class AccountLoginConfiguration : IEntityTypeConfiguration<IdentityUserLogin<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserLogin<Guid>> b)
    {
        b.ToTable("AccountLogins");
        b.Property(x => x.LoginProvider).HasMaxLength(128);
        b.Property(x => x.ProviderKey).HasMaxLength(128);
    }
}

/// <summary>Ключ приложения-аутентификатора и хеши резервных кодов.</summary>
public sealed class AccountTokenConfiguration : IEntityTypeConfiguration<IdentityUserToken<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserToken<Guid>> b)
    {
        b.ToTable("AccountTokens");
        b.Property(x => x.LoginProvider).HasMaxLength(128);
        b.Property(x => x.Name).HasMaxLength(128);
    }
}

/// <summary>
/// Passkeys: открытый ключ и название; секретный ключ остаётся на устройстве. Настройка повторяет схему Identity версии 3
/// целиком: Identity добавляет таблицу passkeys только при своей настройке схемы, а она есть не у всех, кто открывает базу
/// (сайт без неё на этапе миграций, импорт, проверки) — так модель одна и та же везде (проверено 10.11.2026).
/// </summary>
public sealed class AccountPasskeyConfiguration : IEntityTypeConfiguration<IdentityUserPasskey<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserPasskey<Guid>> b)
    {
        b.ToTable("AccountPasskeys");
        b.HasKey(p => p.CredentialId);
        b.Property(p => p.CredentialId).HasMaxLength(1024);
        b.HasOne<AccountUser>().WithMany().HasForeignKey(p => p.UserId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        b.OwnsOne(p => p.Data).ToJson();
    }
}
