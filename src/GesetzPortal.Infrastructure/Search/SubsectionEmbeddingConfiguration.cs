using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GesetzPortal.Infrastructure.Search;

internal sealed class SubsectionEmbeddingConfiguration : IEntityTypeConfiguration<SubsectionEmbedding>
{
    public void Configure(EntityTypeBuilder<SubsectionEmbedding> b)
    {
        b.HasKey(x => x.SubsectionId);

        b.Property(x => x.Model).HasMaxLength(200);
        b.Property(x => x.Embedding).HasColumnType($"vector({SubsectionEmbedding.Dimensions})");

        // HNSW — быстрый приближённый поиск ближайших векторов по косинусному расстоянию
        b.HasIndex(x => x.Embedding)
            .HasMethod("hnsw")
            .HasOperators("vector_cosine_ops");

        b.HasOne(x => x.Subsection)
            .WithOne()
            .HasForeignKey<SubsectionEmbedding>(x => x.SubsectionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
