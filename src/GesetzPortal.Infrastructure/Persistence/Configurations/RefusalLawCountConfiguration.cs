using GesetzPortal.Core.Consultation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GesetzPortal.Infrastructure.Persistence.Configurations;

internal sealed class RefusalLawCountConfiguration : IEntityTypeConfiguration<RefusalLawCount>
{
    public void Configure(EntityTypeBuilder<RefusalLawCount> b)
    {
        b.Property(x => x.LawAbbreviation).HasMaxLength(100);
        // Одна строка на закон и день: счётчик увеличивается запросом INSERT … ON CONFLICT
        b.HasIndex(x => new { x.Date, x.LawAbbreviation }).IsUnique();
    }
}
