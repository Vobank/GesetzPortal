using GesetzPortal.Core.Cases;
using GesetzPortal.Core.Packages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GesetzPortal.Infrastructure.Persistence.Configurations;

// «Дело» (Q28, вариант А, 08.11.2026): вопрос и уточнения; удаляется целиком вместе с разделами.

public sealed class ConsultationCaseConfiguration : IEntityTypeConfiguration<ConsultationCase>
{
    public void Configure(EntityTypeBuilder<ConsultationCase> b)
    {
        b.Property(x => x.Title).HasMaxLength(200);
        b.Property(x => x.Language).HasMaxLength(10);
        b.HasOne<GesetzPortal.Infrastructure.Accounts.AccountUser>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Entries).WithOne().HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.AccountId, x.Number }).IsUnique();
        b.HasIndex(x => x.LastActivityAt);
    }
}

public sealed class CaseEntryConfiguration : IEntityTypeConfiguration<CaseEntry>
{
    public void Configure(EntityTypeBuilder<CaseEntry> b)
    {
        b.Property(x => x.Status).HasMaxLength(20);
        b.Property(x => x.Model).HasMaxLength(100);
        b.HasIndex(x => new { x.CaseId, x.Position }).IsUnique();
    }
}
