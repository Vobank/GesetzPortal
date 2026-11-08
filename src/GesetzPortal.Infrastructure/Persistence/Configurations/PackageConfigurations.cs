using GesetzPortal.Core.Packages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GesetzPortal.Infrastructure.Persistence.Configurations;

// Платные пакеты (шаг h, 07.11.2026). Перечисления — строками (договорённость проекта).

public sealed class CustomerAccountConfiguration : IEntityTypeConfiguration<CustomerAccount>
{
    public void Configure(EntityTypeBuilder<CustomerAccount> b)
    {
        b.Property(x => x.Email).HasMaxLength(254);
        // Один живой аккаунт на адрес; у удалённых адреса нет
        b.HasIndex(x => x.Email).IsUnique();
    }
}

public sealed class CreditEntryConfiguration : IEntityTypeConfiguration<CreditEntry>
{
    public void Configure(EntityTypeBuilder<CreditEntry> b)
    {
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Note).HasMaxLength(200);
        b.HasOne<CustomerAccount>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.AccountId);
        b.HasIndex(x => x.OrderId);
    }
}

public sealed class PackageOrderConfiguration : IEntityTypeConfiguration<PackageOrder>
{
    /// <summary>Последовательность номеров квитанций: по порядку, без повторов.</summary>
    public const string ReceiptSequence = "ReceiptNumbers";

    public void Configure(EntityTypeBuilder<PackageOrder> b)
    {
        b.Property(x => x.PackageCode).HasMaxLength(30);
        b.Property(x => x.Currency).HasMaxLength(3);
        b.Property(x => x.PaymentProvider).HasMaxLength(30);
        b.Property(x => x.PaymentReference).HasMaxLength(100);
        b.Property(x => x.Language).HasMaxLength(10);
        b.Property(x => x.TermsVersion).HasMaxLength(30);
        b.Property(x => x.WithdrawalName).HasMaxLength(200);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.HasOne<CustomerAccount>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.AccountId);
        b.HasIndex(x => x.ReceiptNumber).IsUnique();
    }
}

public sealed class FreeGrantClaimConfiguration : IEntityTypeConfiguration<FreeGrantClaim>
{
    public void Configure(EntityTypeBuilder<FreeGrantClaim> b)
    {
        b.Property(x => x.EmailHash).HasMaxLength(64);
        b.HasIndex(x => x.EmailHash).IsUnique();
    }
}

public sealed class LoginTokenConfiguration : IEntityTypeConfiguration<LoginToken>
{
    public void Configure(EntityTypeBuilder<LoginToken> b)
    {
        b.Property(x => x.Email).HasMaxLength(254);
        b.Property(x => x.TokenHash).HasMaxLength(64);
        b.HasIndex(x => x.TokenHash).IsUnique();
        b.HasIndex(x => x.Email);
    }
}
