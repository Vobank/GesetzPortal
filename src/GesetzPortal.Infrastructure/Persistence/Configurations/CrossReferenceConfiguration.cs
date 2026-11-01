using GesetzPortal.Core.Laws;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GesetzPortal.Infrastructure.Persistence.Configurations;

internal sealed class CrossReferenceConfiguration : IEntityTypeConfiguration<CrossReference>
{
    public void Configure(EntityTypeBuilder<CrossReference> b)
    {
        b.Property(x => x.RawText).HasMaxLength(500);
        // Без значения по умолчанию в базе: EF всегда передаёт вид ссылки сам.
        // (С DEFAULT 'Section' EF не передавал Section — значение по умолчанию у перечисления.)
        b.Property(x => x.TargetKind).HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.TargetLawAbbreviation).HasMaxLength(100);
        b.Property(x => x.TargetLawName).HasMaxLength(300);
        b.Property(x => x.TargetNormNumber).HasMaxLength(50);
        b.Property(x => x.TargetSubsectionNumber).HasMaxLength(10);
        b.Property(x => x.RangeStartNumber).HasMaxLength(50);
        b.Ignore(x => x.IsResolved);
        b.Ignore(x => x.IsInternal);

        // "Какие нормы ссылаются на § 573?" — обратные ссылки для чтения и обучения
        b.HasIndex(x => x.TargetNormId);

        // Быстрый поиск ещё не распознанных ссылок
        b.HasIndex(x => x.TargetLawAbbreviation).HasFilter("\"TargetNormId\" IS NULL");

        b.HasOne(x => x.TargetNorm)
            .WithMany()
            .HasForeignKey(x => x.TargetNormId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
