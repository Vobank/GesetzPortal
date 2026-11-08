using GesetzPortal.Ai;
using GesetzPortal.Ai.Consultation;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Infrastructure.Search;
using GesetzPortal.Tests.Search;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Tests.Consultation;

/// <summary>Второй заход (C15): строка «CHECK:» черновика, нормы — в конец &lt;norms&gt;, поиск норм по базе.</summary>
public class VerifyNormsTests
{
    [Fact]
    public void Check_line_is_removed_and_its_norms_are_returned()
    {
        var (text, requested) = ConsultationPrompt.SplitCheck(
            "STATUS: ANSWER\nJa, nach § 1 KSchG.\n\nNormen: § 1 KSchG\n**CHECK:** § 23 KSchG; § 1 BABRiGeschwV\n");
        Assert.DoesNotContain("CHECK", text);
        Assert.EndsWith("Normen: § 1 KSchG", text);
        Assert.Equal(["§ 23 KSchG", "§ 1 BABRiGeschwV"], requested);

        var (same, none) = ConsultationPrompt.SplitCheck("STATUS: ANSWER\nJa.");
        Assert.Equal("STATUS: ANSWER\nJa.", same);
        Assert.Empty(none);
    }

    [Fact]
    public void Added_norms_go_to_the_end_of_the_norms_block_and_the_rest_stays()
    {
        var user = ConsultationPrompt.BuildUser("Frage?", [new ContextNorm(1, "kschg", "1", "§ 1 KSchG", "Sozial ungerechtfertigte Kündigungen", "Kündigungsschutzgesetz", "Text 1")]);
        var extended = ConsultationPrompt.AppendNorms(user, 1, [new ContextNorm(2, "kschg", "23", "§ 23 KSchG", "Geltungsbereich", "Kündigungsschutzgesetz", "Text 23")]);
        Assert.Contains("[2] § 23 KSchG – Geltungsbereich (Kündigungsschutzgesetz) — added on request (CHECK)\nText 23", extended.Replace("\r\n", "\n"));
        Assert.True(extended.IndexOf("Text 23", StringComparison.Ordinal) < extended.IndexOf("</norms>", StringComparison.Ordinal));
        Assert.EndsWith(user[user.IndexOf("</norms>", StringComparison.Ordinal)..], extended);
        Assert.Contains("CHECK:", ConsultationPrompt.SystemWithCheck);
        Assert.DoesNotContain("CHECK:", ConsultationPrompt.System);
    }
}

/// <summary>Поиск норм из строки CHECK по настоящей базе: несуществующие выбрасываются, сокращение без года находится.</summary>
[Trait("Category", "SearchQuality")]
public class VerifyNormsDbTests
{
    [SearchQualityFact]
    public async Task Requested_norms_are_found_in_all_laws_and_invented_ones_are_dropped()
    {
        var connection = Environment.GetEnvironmentVariable("GESETZPORTAL_DB")
            ?? "Host=localhost;Port=5432;Database=gesetzportal;Username=gesetzportal;Password=dev_password_change_me";
        await using var db = new GesetzPortalDbContext(new DbContextOptionsBuilder<GesetzPortalDbContext>()
            .UseNpgsql(connection, npgsql => npgsql.UseVector()).Options);
        var options = new ConsultationOptions();
        var service = new ConsultationService(db, null!, DependencyInjection.CreateModel(options), options);
        var shown = new[] { new ContextNorm(0, "kschg", "1", "§ 1 KSchG", null, "", "") };

        var added = await service.ResolveRequestedAsync(["§ 23 KSchG", "§ 1 BABRiGeschwV", "§ 9999 KSchG", "§ 1 FantasieG"], shown, CancellationToken.None);
        Assert.Equal(["kschg/23", "babrigeschwv-1978/1"], added.Select(n => $"{n.LawSlug}/{n.Segment}"));
        Assert.Contains("130 km/h", added[1].Text);
        Assert.Contains("BABRiGeschwV", added[1].Citation);
    }

    [SearchQualityFact]
    public async Task Norms_outside_the_core_are_counted_for_the_lawyer_core_norms_are_not()
    {
        var connection = Environment.GetEnvironmentVariable("GESETZPORTAL_DB")
            ?? "Host=localhost;Port=5432;Database=gesetzportal;Username=gesetzportal;Password=dev_password_change_me";
        await using var db = new GesetzPortalDbContext(new DbContextOptionsBuilder<GesetzPortalDbContext>()
            .UseNpgsql(connection, npgsql => npgsql.UseVector()).Options);
        var options = new ConsultationOptions();
        var service = new ConsultationService(db, null!, DependencyInjection.CreateModel(options), options);
        var added = await service.ResolveRequestedAsync(["§ 23 KSchG", "§ 1 BABRiGeschwV"], [], CancellationToken.None);

        async Task<int> Count(string law) =>
            await db.OutsideCoreNormCounts.AsNoTracking().Where(c => c.LawAbbreviation == law).SumAsync(c => (int?)c.Count) ?? 0;
        var before = (await Count("BABRiGeschwV 1978"), await Count("KSchG"));
        await service.CountOutsideCoreAsync(added, CancellationToken.None);
        try
        {
            Assert.Equal(before.Item1 + 1, await Count("BABRiGeschwV 1978"));   // постановление вне ядра — записано
            Assert.Equal(before.Item2, await Count("KSchG"));                    // закон ядра — нет
        }
        finally
        {
            // Проверка не оставляет следов в счётчике для юриста
            await db.Database.ExecuteSqlRawAsync("""UPDATE "OutsideCoreNormCounts" SET "Count" = "Count" - 1 WHERE "LawAbbreviation" = 'BABRiGeschwV 1978' AND "Norm" = '§ 1' AND "Date" = (SELECT max("Date") FROM "OutsideCoreNormCounts")""");
            await db.Database.ExecuteSqlRawAsync("""DELETE FROM "OutsideCoreNormCounts" WHERE "Count" <= 0""");
        }
    }
}
