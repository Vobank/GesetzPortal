using GesetzPortal.Core.Consultation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GesetzPortal.Infrastructure.Persistence.Configurations;

internal sealed class OutsideCoreNormCountConfiguration : IEntityTypeConfiguration<OutsideCoreNormCount>
{
    public void Configure(EntityTypeBuilder<OutsideCoreNormCount> b)
    {
        b.Property(x => x.LawAbbreviation).HasMaxLength(100);
        b.Property(x => x.Norm).HasMaxLength(50);
        // Одна строка на норму и день: счётчик увеличивается запросом INSERT … ON CONFLICT
        b.HasIndex(x => new { x.Date, x.LawAbbreviation, x.Norm }).IsUnique();
    }
}
