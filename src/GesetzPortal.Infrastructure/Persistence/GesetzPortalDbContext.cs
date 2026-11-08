using GesetzPortal.Core.Glossary;
using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Search;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Infrastructure.Persistence;

public sealed class GesetzPortalDbContext(DbContextOptions<GesetzPortalDbContext> options) : DbContext(options)
{
    public DbSet<Law> Laws => Set<Law>();
    public DbSet<StructureNode> StructureNodes => Set<StructureNode>();
    public DbSet<Norm> Norms => Set<Norm>();
    public DbSet<NormVersion> NormVersions => Set<NormVersion>();
    public DbSet<Subsection> Subsections => Set<Subsection>();
    public DbSet<CrossReference> CrossReferences => Set<CrossReference>();

    public DbSet<LegalTerm> LegalTerms => Set<LegalTerm>();
    public DbSet<LegalTermTranslation> LegalTermTranslations => Set<LegalTermTranslation>();
    public DbSet<LegalTermAlias> LegalTermAliases => Set<LegalTermAlias>();
    public DbSet<LegalTermNorm> LegalTermNorms => Set<LegalTermNorm>();

    public DbSet<SubsectionEmbedding> SubsectionEmbeddings => Set<SubsectionEmbedding>();
    public DbSet<TranslatedNormTitle> TranslatedNormTitles => Set<TranslatedNormTitle>();
    public DbSet<GesetzPortal.Core.Feedback.ErrorReport> ErrorReports => Set<GesetzPortal.Core.Feedback.ErrorReport>();

    /// <summary>«Не нашли? Отправить вопрос» (Q26) — только по согласию, без IP, имени и e-mail.</summary>
    public DbSet<GesetzPortal.Core.Feedback.MissedQuery> MissedQueries => Set<GesetzPortal.Core.Feedback.MissedQuery>();

    public DbSet<GesetzPortal.Core.Consultation.RefusalLawCount> RefusalLawCounts => Set<GesetzPortal.Core.Consultation.RefusalLawCount>();

    /// <summary>Нормы вне ядра, принесённые вторым заходом (C15) — для юриста.</summary>
    public DbSet<GesetzPortal.Core.Consultation.OutsideCoreNormCount> OutsideCoreNormCounts => Set<GesetzPortal.Core.Consultation.OutsideCoreNormCount>();

    public DbSet<GesetzPortal.Core.Translation.TitleTranslation> TitleTranslations => Set<GesetzPortal.Core.Translation.TitleTranslation>();

    // Платные пакеты (шаг h, 07.11.2026)
    public DbSet<GesetzPortal.Core.Packages.CustomerAccount> CustomerAccounts => Set<GesetzPortal.Core.Packages.CustomerAccount>();

    public DbSet<GesetzPortal.Core.Packages.CreditEntry> CreditEntries => Set<GesetzPortal.Core.Packages.CreditEntry>();

    public DbSet<GesetzPortal.Core.Packages.PackageOrder> PackageOrders => Set<GesetzPortal.Core.Packages.PackageOrder>();

    public DbSet<GesetzPortal.Core.Packages.LoginToken> LoginTokens => Set<GesetzPortal.Core.Packages.LoginToken>();

    /// <summary>Кому уже выданы бесплатные ответы — только хеш приведённого адреса.</summary>
    public DbSet<GesetzPortal.Core.Packages.FreeGrantClaim> FreeGrantClaims => Set<GesetzPortal.Core.Packages.FreeGrantClaim>();

    /// <summary>«Дела»: вопрос и уточнения (Q28).</summary>
    public DbSet<GesetzPortal.Core.Cases.ConsultationCase> ConsultationCases => Set<GesetzPortal.Core.Cases.ConsultationCase>();

    public DbSet<GesetzPortal.Core.Cases.CaseEntry> CaseEntries => Set<GesetzPortal.Core.Cases.CaseEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Расширение pgvector для смыслового поиска
        modelBuilder.HasPostgresExtension("vector");
        // Поиск законов по названию с опечатками (Q17); индекс по выражению — в миграции LawNameSearch
        modelBuilder.HasPostgresExtension("pg_trgm");
        // Прогрев индексов поиска при запуске сайта (D49a): после перезапуска базы первые поиски шли 1–8 с
        modelBuilder.HasPostgresExtension("pg_prewarm");

        // Номера квитанций пакетов — по порядку, без повторов (шаг h)
        modelBuilder.HasSequence<int>(Configurations.PackageOrderConfiguration.ReceiptSequence);

        // Все настройки таблиц лежат в папке Configurations, по файлу на сущность
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(GesetzPortalDbContext).Assembly);
    }
}
