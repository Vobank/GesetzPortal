using GesetzPortal.Core.Laws;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GesetzPortal.Infrastructure.Persistence.Configurations;

internal sealed class NormConfiguration : IEntityTypeConfiguration<Norm>
{
    public void Configure(EntityTypeBuilder<Norm> b)
    {
        b.Property(x => x.SourceId).HasMaxLength(100);
        b.Property(x => x.Designation).HasMaxLength(200);
        b.Property(x => x.Number).HasMaxLength(50);
        b.Property(x => x.Title).HasMaxLength(2000);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(30);

        // Вычисляемые свойства — не колонки
        b.Ignore(x => x.CurrentVersion);

        b.HasIndex(x => x.SourceId).IsUnique();
        b.HasIndex(x => new { x.LawId, x.Order });
        // Быстрый переход по адресу /gesetze/bgb/535
        b.HasIndex(x => new { x.LawId, x.Number });
        // Поиск по заголовкам норм (LawSearch.TitleSearchAsync): индекс по to_tsvector('german', "Title").
        // Без него каждый запрос заново разбирал все ~108 тыс. заголовков (~0,16 с при всех законах)
        b.HasIndex(x => x.Title).HasMethod("GIN").IsTsVectorExpressionIndex("german");

        b.HasMany(x => x.Versions).WithOne(x => x.Norm).HasForeignKey(x => x.NormId).OnDelete(DeleteBehavior.Cascade);
    }
}
