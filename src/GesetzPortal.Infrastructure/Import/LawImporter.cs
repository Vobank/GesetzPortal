using System.Security.Cryptography;
using System.Text;
using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Gii;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GesetzPortal.Infrastructure.Import;

public enum LawImportStatus { Created, Updated, Unchanged, NotFound }

public sealed record LawImportResult(string Slug, LawImportStatus Status, int? LawId = null,
    int NewVersions = 0, int ClosedVersions = 0)
{
    public override string ToString() => Status switch
    {
        LawImportStatus.Created or LawImportStatus.Updated =>
            $"{Slug}: {Status}, новых редакций {NewVersions}, закрытых {ClosedVersions}",
        _ => $"{Slug}: {Status}",
    };
}

/// <summary>
/// Импорт одного закона: скачивает XML, сравнивает с базой и сохраняет только изменения.
/// Изменённая норма получает новую редакцию, старая закрывается датой — история сохраняется.
/// </summary>
/// <remarks>
/// gesetze-im-internet.de публикует только действующий текст, без истории и без дат вступления
/// изменений в силу. Поэтому <see cref="NormVersion.ValidFrom"/> здесь — дата, когда изменение
/// появилось в нашей базе. Точные даты можно будет взять позже из NeuRIS (rechtsinformationen.bund.de).
/// </remarks>
public sealed class LawImporter(
    GesetzPortalDbContext db,
    GiiClient gii,
    TimeProvider time,
    ILogger<LawImporter> logger)
{
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    /// <param name="reparse">
    /// Разобрать закон заново, даже если файл не изменился. Нужно после улучшения парсера:
    /// тексты и редакции остаются прежними, а ссылки между нормами пересоздаются.
    /// </param>
    /// <param name="slug">Папка закона на gesetze-im-internet.de (<see cref="Law.SourceSlug"/>).</param>
    public async Task<LawImportResult> ImportAsync(string slug, bool reparse, CancellationToken ct)
    {
        var xml = await gii.DownloadLawXmlAsync(slug, ct);
        if (xml is null) return new(slug, LawImportStatus.NotFound);
        return await ImportSourceAsync(slug, xml, reparse, bytes =>
        {
            using var stream = new MemoryStream(bytes);
            return GiiXmlParser.Parse(stream);
        }, null, ct);
    }

    /// <summary>
    /// Импорт из уже скачанного источника — gesetze-im-internet.de или EUR-Lex (D45): тот же порядок редакций, оглавления
    /// и ссылок. <paramref name="area"/> — отрасль из справочника для актов, которых нет в <see cref="LawCatalog"/>.
    /// </summary>
    public async Task<LawImportResult> ImportSourceAsync(string slug, byte[] source, bool reparse, Func<byte[], GiiLaw> parse,
        LegalArea? area, CancellationToken ct)
    {
        var xml = source;
        var sourceHash = Sha256Hex(xml);
        var law = await db.Laws.SingleOrDefaultAsync(l => l.SourceSlug == slug, ct);
        if (law is not null && law.SourceHash == sourceHash && !reparse)
        {
            law.LastCheckedAt = time.GetUtcNow();
            await db.SaveChangesAsync(ct);
            return new(slug, LawImportStatus.Unchanged, law.Id);
        }

        var parsed = parse(xml);

        var now = time.GetUtcNow();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, Berlin).DateTime);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // ---- Закон ----
        var isNew = law is null;
        if (law is null)
        {
            law = new Law
            {
                Slug = slug,
                SourceSlug = slug,
                Abbreviation = parsed.Abbreviation,
                Title = parsed.Title,
                IsConsultationEnabled = LawCatalog.IsConsultationCore(slug),
            };
            db.Laws.Add(law);
        }

        law.Abbreviation = parsed.Abbreviation;
        law.OfficialAbbreviation = parsed.OfficialAbbreviation;
        law.Title = parsed.Title;
        law.ShortTitle = parsed.ShortTitle;
        law.EnactedOn = parsed.EnactedOn;
        law.PublicationReference = parsed.PublicationReference;
        law.StatusNote = parsed.StatusNote;
        law.Kind = GuessKind(parsed);
        // Отрасль из справочника — всегда (ручная разметка); остальные — из law-areas.json после импорта (LawAreaSync, Q18)
        var catalogArea = LawCatalog.AreaFor(parsed.OfficialAbbreviation, parsed.Abbreviation);
        if (area is { } given && catalogArea == LegalArea.Unclassified) catalogArea = given;
        if (catalogArea != LegalArea.Unclassified)
        {
            law.Area = catalogArea;
            law.AreaSource = LegalAreaSource.Catalog;
        }
        law.SourceHash = sourceHash;
        law.LastImportedAt = now;
        law.LastCheckedAt = now;
        law.Slug = await SiteSlugAsync(law, ct);
        await db.SaveChangesAsync(ct);

        // ---- Оглавление: пересоздаём целиком, это только навигация ----
        if (!isNew)
        {
            var oldNodes = db.StructureNodes.Where(s => s.LawId == law.Id);
            await oldNodes.ExecuteUpdateAsync(s => s.SetProperty(x => x.ParentId, (int?)null), ct);
            await oldNodes.ExecuteDeleteAsync(ct);
        }

        var nodesByCode = new Dictionary<string, StructureNode>();
        foreach (var n in parsed.StructureNodes)
        {
            var node = new StructureNode
            {
                LawId = law.Id,
                Code = n.Code,
                Designation = n.Designation,
                Title = n.Title,
                Order = n.Order,
                Parent = n.ParentCode is { } parentCode ? nodesByCode.GetValueOrDefault(parentCode) : null,
            };
            nodesByCode[n.Code] = node;
            db.StructureNodes.Add(node);
        }

        // ---- Нормы ----
        var existing = isNew
            ? new Dictionary<string, Norm>()
            : await db.Norms
                .Where(n => n.LawId == law.Id)
                .Include(n => n.Versions.Where(v => v.ValidTo == null))
                .ToDictionaryAsync(n => n.SourceId, ct);

        var pending = new List<(Norm Norm, NormVersion? Reused, GiiNorm Parsed, string Hash)>();
        var unchanged = new List<(Norm Norm, GiiNorm Parsed)>();
        var closed = 0;

        foreach (var p in parsed.Norms)
        {
            if (!existing.Remove(p.SourceId, out var norm))
            {
                norm = new Norm { LawId = law.Id, SourceId = p.SourceId, Designation = p.Designation };
                db.Norms.Add(norm);
            }

            norm.Kind = p.Kind;
            norm.Designation = p.Designation;
            norm.Number = p.Number;
            norm.Title = p.Title;
            norm.Order = p.Order;
            norm.StructureNode = p.StructureCode is { } code ? nodesByCode.GetValueOrDefault(code) : null;

            var hash = NormHash(p);
            var current = norm.Versions.FirstOrDefault(v => v.ValidTo == null);
            if (current?.ContentHash == hash)
            {
                unchanged.Add((norm, p));
                continue;
            }

            if (current is not null && current.ValidFrom >= today)
            {
                // Норма уже менялась сегодня — обновляем ту же редакцию, а не плодим однодневные
                await db.Subsections.Where(s => s.NormVersionId == current.Id).ExecuteDeleteAsync(ct);
                pending.Add((norm, current, p, hash));
            }
            else
            {
                if (current is not null)
                {
                    current.ValidTo = today.AddDays(-1);
                    closed++;
                }
                pending.Add((norm, null, p, hash));
            }
        }

        // Нормы, исчезнувшие из закона: закрываем действующую редакцию, саму норму сохраняем
        foreach (var gone in existing.Values)
        {
            if (gone.Versions.FirstOrDefault(v => v.ValidTo == null) is { } current)
            {
                current.ValidTo = current.ValidFrom >= today ? current.ValidFrom : today.AddDays(-1);
                closed++;
            }
        }

        // Сначала сохраняем закрытие старых редакций, потом добавляем новые:
        // база не допускает двух действующих редакций одной нормы одновременно
        await db.SaveChangesAsync(ct);

        if (reparse) await RebuildReferencesAsync(law.Id, unchanged, ct);

        foreach (var (norm, reused, p, hash) in pending)
        {
            var version = reused ?? new NormVersion { ValidFrom = today, ContentHash = hash };
            version.ContentHash = hash;
            version.IsRepealed = p.IsRepealed;
            version.ImportedAt = now;

            var order = 0;
            foreach (var s in p.Subsections)
            {
                var subsection = new Subsection { Number = s.Number, Order = ++order, Text = s.Text, Html = s.Html };
                foreach (var r in s.References)
                    subsection.OutgoingReferences.Add(ToEntity(r));
                version.Subsections.Add(subsection);
            }

            if (reused is null) norm.Versions.Add(version);
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        db.ChangeTracker.Clear();

        var result = new LawImportResult(slug, isNew ? LawImportStatus.Created : LawImportStatus.Updated,
            law.Id, pending.Count, closed);
        logger.LogInformation("Импорт {Result}", result);
        return result;
    }

    /// <summary>
    /// Пересоздаёт ссылки в действующих редакциях закона: старые удаляются,
    /// для неизменённых норм ссылки строятся заново из свежего разбора, а HTML абзацев
    /// обновляется (это только оформление; текст и редакции не меняются).
    /// Нормы с новыми редакциями получат ссылки вместе с новыми абзацами.
    /// </summary>
    private async Task RebuildReferencesAsync(int lawId, List<(Norm Norm, GiiNorm Parsed)> unchanged, CancellationToken ct)
    {
        await db.CrossReferences
            .Where(r => r.SourceSubsection.NormVersion.Norm.LawId == lawId && r.SourceSubsection.NormVersion.ValidTo == null)
            .ExecuteDeleteAsync(ct);

        if (unchanged.Count == 0) return;

        var parsedByNormId = unchanged.ToDictionary(u => u.Norm.Id, u => u.Parsed);
        var normIds = parsedByNormId.Keys.ToList();

        var subsections = await db.Subsections
            .Where(s => normIds.Contains(s.NormVersion.NormId) && s.NormVersion.ValidTo == null)
            .Select(s => new { Entity = s, s.NormVersion.NormId })
            .ToListAsync(ct);

        // Текст не изменился, поэтому абзацы совпадают с разбором по порядку
        foreach (var s in subsections)
        {
            var parsedSubsections = parsedByNormId[s.NormId].Subsections;
            if (s.Entity.Order < 1 || s.Entity.Order > parsedSubsections.Count) continue;

            var parsed = parsedSubsections[s.Entity.Order - 1];
            if (s.Entity.Html != parsed.Html) s.Entity.Html = parsed.Html;

            foreach (var r in parsed.References)
            {
                var entity = ToEntity(r);
                entity.SourceSubsectionId = s.Entity.Id;
                db.CrossReferences.Add(entity);
            }
        }
    }

    /// <summary>
    /// Адрес на сайте: из сокращения ("aufenthg", "sgb-xii"). Если он занят другим законом
    /// (одинаковое сокращение) — папка на gesetze-im-internet.de, затем она же с номером.
    /// Пересчитывается при каждом разборе закона.
    /// </summary>
    private async Task<string> SiteSlugAsync(Law law, CancellationToken ct)
    {
        var wanted = LawNames.UrlSlug(law.DisplayAbbreviation);
        var candidates = new List<string>();
        if (wanted.Length > 0) candidates.Add(wanted);
        candidates.Add(law.SourceSlug);
        for (var i = 2; i < 10; i++) candidates.Add($"{law.SourceSlug}-{i}");

        foreach (var candidate in candidates)
        {
            var taken = await db.Laws.AnyAsync(l => l.Slug == candidate && l.SourceSlug != law.SourceSlug, ct);
            if (!taken) return candidate;
        }
        throw new InvalidOperationException($"Не удалось подобрать адрес на сайте для закона {law.SourceSlug}.");
    }

    private static CrossReference ToEntity(GiiReference r) => new()
    {
        RawText = Truncate(r.RawText, 500),
        TargetKind = r.Kind,
        TargetLawAbbreviation = r.LawAbbreviation is { } a ? Truncate(a, 100) : null,
        TargetLawName = r.LawName is { } n ? Truncate(n, 300) : null,
        IsExternal = r.IsExternal,
        TargetNormNumber = Truncate(r.NormNumber, 50),
        TargetSubsectionNumber = r.SubsectionNumber is { } sn ? Truncate(sn, 10) : null,
        RangeStartNumber = r.RangeStart is { } rs ? Truncate(rs, 50) : null,
    };

    private static LawKind GuessKind(GiiLaw law)
    {
        var title = law.Title;
        if (title.Contains("verordnung", StringComparison.OrdinalIgnoreCase)) return LawKind.Ordinance;
        if (title.Contains("gesetz", StringComparison.OrdinalIgnoreCase)
            || title.Contains("ordnung", StringComparison.OrdinalIgnoreCase)) return LawKind.Law;
        return LawKind.Other;
    }

    /// <summary>Отпечаток содержания нормы: меняется только при изменении текста, заголовка или статуса.</summary>
    private static string NormHash(GiiNorm n)
    {
        var sb = new StringBuilder();
        sb.Append(n.Title).Append('\u001F').Append(n.IsRepealed).Append('\u001E');
        foreach (var s in n.Subsections)
            sb.Append(s.Number).Append('\u001F').Append(s.Text).Append('\u001E');
        return Sha256Hex(Encoding.UTF8.GetBytes(sb.ToString()));
    }

    private static string Sha256Hex(byte[] data) => Convert.ToHexStringLower(SHA256.HashData(data));

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
