using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using GesetzPortal.Infrastructure.Gii;
using GesetzPortal.Infrastructure.Glossary;
using GesetzPortal.Infrastructure.Import;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Infrastructure.Search;
using Microsoft.Extensions.Options;

namespace GesetzPortal.Importer;

/// <summary>
/// Фоновый сервис: обновляет законы по расписанию (<see cref="ImportOptions.Schedule"/>: каждый день или раз в неделю, D36);
/// при запуске — сразу, если с прошлого обновления прошло больше интервала. Ручной запуск (ExitAfterRun) — сразу.
/// Ошибка в одном законе не останавливает весь прогон.
/// </summary>
public sealed class ImportWorker(
    IServiceScopeFactory scopes,
    GiiClient gii,
    IOptions<ImportOptions> options,
    TimeProvider time,
    IHostApplicationLifetime lifetime,
    ILogger<ImportWorker> logger) : BackgroundService
{
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var o = options.Value;

        if (!await CanConnectAsync(ct))
        {
            logger.LogCritical("Нет подключения к базе данных. Запущен ли Docker и применены ли миграции (db-migrate.ps1)?");
            lifetime.StopApplication();
            return;
        }

        if (o.ExitAfterRun)
        {
            // Ручной запуск (в т. ч. TranslateOnly, GlossaryOnly …) — сразу
            if (o.RunOnStartup) await RunOnceAsync(o, ct);
            lifetime.StopApplication();
            return;
        }

        // Служба: при запуске — только если обновление просрочено (компьютер был выключен)
        DateTimeOffset? lastUpdate;
        using (var scope = scopes.CreateScope())
            lastUpdate = await scope.ServiceProvider.GetRequiredService<GesetzPortal.Infrastructure.Reading.LawReader>().GetLastUpdateAsync(ct);
        if (o.RunOnStartup && UpdateSchedule.IsOverdue(lastUpdate, time.GetUtcNow(), o.Schedule))
        {
            logger.LogInformation("Прошлое обновление — {Last}; прошло больше интервала ({Schedule}) — обновляю сейчас",
                lastUpdate?.ToString("dd.MM.yyyy HH:mm") ?? "не было", o.Schedule);
            await RunOnceAsync(o, ct);
        }

        while (!ct.IsCancellationRequested)
        {
            var nowBerlin = TimeZoneInfo.ConvertTime(time.GetUtcNow(), Berlin);
            var next = UpdateSchedule.NextRun(nowBerlin, o.Schedule, o.WeeklyOn, o.DailyAt);
            var delay = next - nowBerlin;
            if (delay < TimeSpan.FromMinutes(1)) delay = TimeSpan.FromMinutes(1);
            logger.LogInformation("Следующее обновление — {Next} (через {Hours:F1} ч)", next.ToString("dd.MM.yyyy HH:mm"), delay.TotalHours);
            await Task.Delay(delay, time, ct);
            await RunOnceAsync(o, ct);
        }
    }

    private async Task RunOnceAsync(ImportOptions o, CancellationToken ct)
    {
        if (o.ReplaceTranslations is { Length: > 0 } replace)
        {
            using var scope = scopes.CreateScope();
            var backup = scope.ServiceProvider.GetRequiredService<GesetzPortal.Infrastructure.Translation.TitleTranslationBackup>();
            var file = GesetzPortal.Infrastructure.RepositoryPaths.Resolve(replace);
            var (before, after) = await backup.ReplaceAllAsync(file, ct);
            logger.LogInformation("Переводы заголовков заменены из {File} одной транзакцией: было {Before}, стало {After}", file, before, after);
            return;
        }
        if (o.ExportTranslations is { Length: > 0 } || o.RestoreTranslations is { Length: > 0 })
        {
            using var scope = scopes.CreateScope();
            var backup = scope.ServiceProvider.GetRequiredService<GesetzPortal.Infrastructure.Translation.TitleTranslationBackup>();
            if (o.RestoreTranslations is { Length: > 0 } restore && GesetzPortal.Infrastructure.RepositoryPaths.Resolve(restore) is var from)
                logger.LogInformation("Восстановлено переводов заголовков из {File}: {Count} (только недостающие)",
                    from, await backup.ImportAsync(from, ct));
            if (o.ExportTranslations is { Length: > 0 } export && GesetzPortal.Infrastructure.RepositoryPaths.Resolve(export) is var to)
                logger.LogInformation("Выгружено переводов заголовков в {File}: {Count}", to, await backup.ExportAsync(to, ct));
            return;
        }
        if (o.EurLex is { Length: > 0 } celexList)
        {
            await ImportEurLexAsync(celexList, o.ForceReparse, ct);
            return;
        }
        // Словарь синонимов (Q14) — из файла в базу при каждом прогоне: файл короткий, это секунды.
        // Обычно — после законов: нормы словаря из только что загруженных законов уже есть в базе
        if (o.GlossaryOnly)
        {
            await SyncGlossaryAsync(ct);
            return;
        }
        if (o.TranslateOnly)
        {
            await TranslateTitlesAsync(force: true, ct);
            await IndexTranslatedTitlesAsync(ct);
            return;
        }
        if (o.ResolveOnly)
        {
            using var scope = scopes.CreateScope();
            await scope.ServiceProvider.GetRequiredService<ReferenceResolver>().ResolveAsync(null, ct);
            return;
        }
        if (o.FiguresOnly)
        {
            await CheckFiguresAsync(ct);
            return;
        }
        if (o.TitleIndexOnly)
        {
            await IndexTranslatedTitlesAsync(ct);
            return;
        }

        var stopwatch = Stopwatch.StartNew();
        var slugs = await SelectLawsAsync(o, ct);
        logger.LogInformation("Импорт начат: режим {Mode}, законов {Count}{Reparse}", o.Mode, slugs.Count,
            o.ForceReparse ? ", повторный разбор всех законов" : "");

        var counts = new Dictionary<LawImportStatus, int>();
        var failed = new List<string>();

        for (var i = 0; i < slugs.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var slug = slugs[i];
            try
            {
                using var scope = scopes.CreateScope();
                var importer = scope.ServiceProvider.GetRequiredService<LawImporter>();
                var result = await importer.ImportAsync(slug, o.ForceReparse, ct);
                counts[result.Status] = counts.GetValueOrDefault(result.Status) + 1;

                if (result.Status == LawImportStatus.NotFound)
                    logger.LogWarning("Закон '{Slug}' не найден на gesetze-im-internet.de", slug);

                // Ссылки внутри закона и на уже загруженные законы
                if (result.Status is LawImportStatus.Created or LawImportStatus.Updated && result.LawId is { } lawId)
                    await scope.ServiceProvider.GetRequiredService<ReferenceResolver>().ResolveAsync(lawId, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failed.Add(slug);
                logger.LogError(ex, "Ошибка импорта закона '{Slug}'", slug);
            }

            if ((i + 1) % 100 == 0)
                logger.LogInformation("Прогресс: {Done} из {Total}", i + 1, slugs.Count);

            if (o.DelayBetweenLawsMs > 0 && i + 1 < slugs.Count)
                await Task.Delay(o.DelayBetweenLawsMs, ct);
        }

        // Финальный проход: ссылки на законы, которые загрузились позже ссылающихся
        using (var scope = scopes.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ReferenceResolver>().ResolveAsync(null, ct);
            // «Вес» законов для поиска на сайте (S11) — по ссылкам, распознанным выше
            var changed = await scope.ServiceProvider.GetRequiredService<LawImportance>().RecalculateAsync(ct);
            logger.LogInformation("Вес законов по ссылкам пересчитан, изменился у {Count}", changed);
        }

        logger.LogInformation(
            "Импорт завершён за {Minutes:F1} мин. Новых: {Created}, обновлено: {Updated}, без изменений: {Unchanged}, не найдено: {NotFound}, ошибок: {Failed}",
            stopwatch.Elapsed.TotalMinutes,
            counts.GetValueOrDefault(LawImportStatus.Created),
            counts.GetValueOrDefault(LawImportStatus.Updated),
            counts.GetValueOrDefault(LawImportStatus.Unchanged),
            counts.GetValueOrDefault(LawImportStatus.NotFound),
            failed.Count);

        if (failed.Count > 0)
            logger.LogWarning("Законы с ошибками: {Slugs}", string.Join(", ", failed));

        await SyncGlossaryAsync(ct);
        await IndexEmbeddingsAsync(ct);
        // Новые и изменённые заголовки — перевод сразу после импорта (Q22), если включено
        await TranslateTitlesAsync(force: false, ct);
        await IndexTranslatedTitlesAsync(ct);
        await CheckTopicsAsync(ct);
        await CheckFiguresAsync(ct);
        await DeleteOldErrorReportsAsync(ct);
    }

    /// <summary>
    /// Темы (пункт 4.4): если у нормы, на которой основан текст темы, появилась новая редакция — тема «нужна проверка»
    /// (страница темы показывает это сама; здесь — запись в журнал для отчёта владельцу).
    /// </summary>
    /// <summary>Акты ЕС с EUR-Lex (D45): скачать, разобрать, сохранить; затем ссылки на них из немецких законов.</summary>
    private async Task ImportEurLexAsync(string celexList, bool reparse, CancellationToken ct)
    {
        // Актуальная редакция (D45b): последняя сводная редакция Бюро публикаций + немецкие исправления, которых в ней ещё нет
        var reports = new List<GesetzPortal.Infrastructure.EurLex.EurLexImportReport>();
        foreach (var celex in celexList.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            using var scope = scopes.CreateScope();
            var updater = scope.ServiceProvider.GetRequiredService<GesetzPortal.Infrastructure.EurLex.EurLexUpdater>();
            if (await updater.ImportAsync(celex, reparse, ct) is { } report) reports.Add(report);
        }
        if (options.Value.EurLexReport is { Length: > 0 } reportArg && GesetzPortal.Infrastructure.RepositoryPaths.Resolve(reportArg) is var reportPath)
        {
            await File.WriteAllTextAsync(reportPath, GesetzPortal.Infrastructure.EurLex.EurLexUpdater.Markdown(reports), ct);
            logger.LogInformation("Отчёт о редакциях актов ЕС: {Path}", reportPath);
        }
        using (var scope = scopes.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ReferenceResolver>().ResolveAsync(null, ct);
        await IndexEmbeddingsAsync(ct);   // поиск по смыслу — локально (Ollama), бесплатно
    }

    /// <summary>
    /// Суммы и ставки в текстах (D69): норма-источник изменилась после сверки, пропали слова-источник или вышло новое
    /// ежегодное постановление — «проверить» (в журнал; страница редакции и пометки «проверено» — на сайте сами).
    /// </summary>
    private async Task CheckFiguresAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var check = scope.ServiceProvider.GetRequiredService<GesetzPortal.Infrastructure.Editorial.FigureCheck>();
        var registry = GesetzPortal.Infrastructure.Editorial.FigureRegistry.Load();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), Berlin).DateTime);
        var issues = await check.CheckAsync(registry, today, ct);
        if (issues.Count == 0)
            logger.LogInformation("Цифры в текстах: все {Count} совпадают с законами", registry.Figures.Count);
        foreach (var i in issues)
            logger.LogWarning("Цифры: проверить {Value} ({What}) — {Reason}; где: {Uses}", i.Value, i.What, i.Reason, string.Join(", ", i.Uses));
    }

    private async Task CheckTopicsAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<GesetzPortal.Infrastructure.Topics.TopicCatalog>();
        var norms = scope.ServiceProvider.GetRequiredService<GesetzPortal.Infrastructure.Topics.TopicNorms>();
        foreach (var topic in catalog.Topics)
        {
            var review = await norms.NeedsReviewAsync(topic, ct);
            if (review.Count > 0)
                logger.LogWarning("Тема «{Topic}» — нужна проверка: {Changes}", topic.Slug, string.Join("; ", review));
        }
    }

    /// <summary>
    /// Перевод заголовков, которых ещё нет в базе (Q22). Платно — только при TitleTranslation:Enabled (или явном
    /// TranslateOnly). Ошибка API (нет ключа, нет кредитов) импорт не прерывает — записывается в журнал.
    /// </summary>
    private async Task TranslateTitlesAsync(bool force, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var translationOptions = scope.ServiceProvider.GetRequiredService<GesetzPortal.Ai.Translation.TitleTranslationOptions>();
        if (!force && !translationOptions.Enabled) return;
        var sync = scope.ServiceProvider.GetRequiredService<GesetzPortal.Ai.Translation.TitleTranslationSync>();
        foreach (var s in await sync.RunAsync(ct))
        {
            logger.LogInformation(
                "Перевод заголовков на {Lang} ({Kind}): нужно {Needed}, переведено {Done}, не прошло проверку {Failed}; токены {In} + {Out}, стоимость ${Cost:F4}",
                s.Language, s.Kind, s.Needed, s.Translated, s.Failed, s.InputTokens, s.OutputTokens, s.CostUsd);
            // Что не переведено — не теряется: в базе его нет, следующий прогон возьмёт его первым делом
            if (s.StoppedByBudget)
                logger.LogWarning(
                    "Перевод заголовков ОСТАНОВЛЕН: достигнут предел ${Max} за прогон. Не переведено {Remaining} ({Kind}) — переведутся при следующем прогоне",
                    s.MaxCostUsd, s.Remaining, s.Kind);
            else if (s.Remaining > 0)
                logger.LogInformation("Не переведено {Remaining} ({Kind}, не прошли проверку) — повторятся при следующем прогоне", s.Remaining, s.Kind);
            if (s.Error is not null)
                logger.LogError("Перевод заголовков прерван: {Error}. Не переведено {Remaining} ({Kind}) — переведутся при следующем прогоне",
                    s.Error.TrimEnd('.'), s.Remaining, s.Kind); // без двойной точки «пуста..»
        }
    }

    /// <summary>Сообщения «Сообщить об ошибке» старше полугода удаляются (обещано в черновике Datenschutzerklärung).</summary>
    private async Task DeleteOldErrorReportsAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GesetzPortal.Infrastructure.Persistence.GesetzPortalDbContext>();
        var limit = DateTimeOffset.UtcNow.AddMonths(-6);
        var removed = await db.ErrorReports.Where(r => r.CreatedAt < limit).ExecuteDeleteAsync(ct);
        if (removed > 0) logger.LogInformation("Удалено старых сообщений об ошибках: {Count}", removed);
        // «Не нашли? Отправить вопрос» (Q26) — тоже полгода
        var missed = await scope.ServiceProvider.GetRequiredService<GesetzPortal.Infrastructure.Reading.MissedQueryStore>().DeleteOldAsync(ct);
        if (missed > 0) logger.LogInformation("Удалено старых отправленных вопросов: {Count}", missed);
    }

    /// <summary>«Паспорта» норм на языках перевода для поиска (S14a). Без Ollama импорт не прерывается.</summary>
    private async Task IndexTranslatedTitlesAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var languages = scope.ServiceProvider.GetRequiredService<GesetzPortal.Ai.Translation.TitleTranslationOptions>().Languages;
        var indexer = scope.ServiceProvider.GetRequiredService<GesetzPortal.Infrastructure.Search.TranslatedTitleIndexer>();
        foreach (var lang in languages.Where(l => l != "de"))
        {
            try { await indexer.IndexAsync(lang, ct); }
            catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException && !ct.IsCancellationRequested)
            {
                logger.LogWarning("Паспорта норм ({Lang}) не построены: {Message}", lang, ex.Message);
            }
        }
    }

    /// <summary>Векторы для смыслового поиска (законы ядра). Без Ollama импорт не прерывается.</summary>
    private async Task IndexEmbeddingsAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        if (!scope.ServiceProvider.GetRequiredService<EmbeddingOptions>().Enabled) return;
        try
        {
            var count = await scope.ServiceProvider.GetRequiredService<EmbeddingIndexer>().IndexAsync(ct);
            if (count > 0) logger.LogInformation("Посчитано векторов: {Count}", count);
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning("Векторы не посчитаны: {Message} Запустите: docker compose up -d", ex.Message);
        }
    }

    private async Task<IReadOnlyList<string>> SelectLawsAsync(ImportOptions o, CancellationToken ct)
    {
        IEnumerable<string> slugs = o.Mode switch
        {
            ImportMode.All => (await gii.GetTableOfContentsAsync(ct)).Select(e => e.Slug),
            ImportMode.List => o.Laws,
            _ => LawCatalog.ConsultationCore.Concat(o.Laws),
        };

        // В режиме All ядро идёт первым, чтобы главные законы были доступны как можно раньше
        if (o.Mode == ImportMode.All)
            slugs = LawCatalog.ConsultationCore.Concat(slugs);

        return slugs
            .Select(s => s.Trim().ToLowerInvariant())
            .Where(s => s.Length > 0)
            .Distinct()
            .ToList();
    }

    private async Task SyncGlossaryAsync(CancellationToken ct)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var result = await scope.ServiceProvider.GetRequiredService<GlossarySync>()
                .SyncAsync(GlossarySync.LoadEmbedded(), ct);
            logger.LogInformation("Словарь синонимов: терминов {Terms}, слов {Aliases}, норм-якорей {Norms}",
                result.Terms, result.Aliases, result.Norms);
            if (result.MissingNorms.Count > 0)
                logger.LogWarning("Нормы словаря не найдены в базе: {Missing}", string.Join(", ", result.MissingNorms));

            // Юридический глоссарий (Q16) — после словаря: его основная норма главнее первой нормы словаря
            var glossary = await scope.ServiceProvider.GetRequiredService<TermGlossarySync>()
                .SyncAsync(TermGlossarySync.LoadEmbedded(), ct);
            logger.LogInformation("Глоссарий: терминов {Terms}, переводов {Translations}", glossary.Terms, glossary.Translations);
            if (glossary.MissingNorms.Count > 0)
                logger.LogWarning("Нормы глоссария не найдены в базе: {Missing}", string.Join(", ", glossary.MissingNorms));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Ошибка переноса словаря синонимов в базу");
        }

        // Отрасли законов (Q18) — из law-areas.json; справочник LawCatalog важнее файла
        try
        {
            using var scope = scopes.CreateScope();
            var areas = await scope.ServiceProvider.GetRequiredService<GesetzPortal.Infrastructure.Areas.LawAreaSync>()
                .SyncAsync(GesetzPortal.Infrastructure.Areas.LawAreaSync.LoadEmbedded(), ct);
            logger.LogInformation("Отрасли законов: изменено {Applied}, без изменений {Unchanged}", areas.Applied, areas.Unchanged);
            if (areas.MissingLaws.Count > 0)
                logger.LogWarning("Законы файла отраслей не найдены в базе: {Missing}", string.Join(", ", areas.MissingLaws.Take(50)));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Ошибка переноса отраслей законов в базу");
        }
    }

    private async Task<bool> CanConnectAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GesetzPortalDbContext>();
        try { return await db.Database.CanConnectAsync(ct); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Ошибка подключения к базе");
            return false;
        }
    }

}
