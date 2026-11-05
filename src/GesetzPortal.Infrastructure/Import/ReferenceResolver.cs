using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Gii;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GesetzPortal.Infrastructure.Import;

/// <summary>
/// Связывает ссылки между нормами с конкретными нормами в базе.
/// Правила:
/// <list type="bullet">
/// <item>внешние ссылки (акты ЕС) не связываются никогда;</item>
/// <item>закон ищется по сокращению или полному названию; если закона нет в базе, ссылка ждёт —
///   она никогда не «проваливается» в тот же закон;</item>
/// <item>"Artikel N" ищется только среди статей, "§ N" — только среди параграфов;</item>
/// <item>книга SGB без слова "Sozialgesetzbuch" ("§ 47 des Dritten Buches") понятна только
///   внутри SGB: из SGB II это SGB III; из других законов такая ссылка не связывается;</item>
/// <item>"Artikel N" без закона в законе, где нет ни одной статьи (только §), — ссылка на другой акт (почти всегда
///   регламент или директиву ЕС, названные дальше в цепочке «in Verbindung mit …»): помечается внешней (D34).</item>
/// </list>
/// Запускается после импорта каждого закона и в конце всего прогона.
/// </summary>
public sealed partial class ReferenceResolver(GesetzPortalDbContext db, ILogger<ReferenceResolver> logger)
{
    private const int BatchSize = 5000;

    /// <summary>Слишком общие названия, по которым закон однозначно не определить.</summary>
    private static readonly HashSet<string> GenericNameKeys = ["gesetz", "verordnung", "ordnung", "abkomm", "übereinkomm", "vertrag", "konvention"];

    /// <param name="sourceLawId">Только ссылки из этого закона; null — все нераспознанные.</param>
    public async Task<int> ResolveAsync(int? sourceLawId, CancellationToken ct)
    {
        var (byAbbreviation, byName, sgbLaws) = await LoadLawIndexAsync(ct);
        var normsByLaw = new Dictionary<int, LawNorms>();
        var resolved = 0;
        var rangeMembers = 0;
        var external = 0;
        long lastId = 0;

        while (true)
        {
            var query = db.CrossReferences.Where(r => r.TargetNormId == null && !r.IsExternal && r.Id > lastId);
            if (sourceLawId is { } id)
                query = query.Where(r => r.SourceSubsection.NormVersion.Norm.LawId == id);

            var batch = await query
                .OrderBy(r => r.Id)
                .Take(BatchSize)
                .Select(r => new
                {
                    r.Id,
                    r.TargetKind,
                    r.TargetLawAbbreviation,
                    r.TargetLawName,
                    r.TargetNormNumber,
                    r.RangeStartNumber,
                    r.SourceSubsectionId,
                    r.RawText,
                    SourceLawId = r.SourceSubsection.NormVersion.Norm.LawId,
                })
                .ToListAsync(ct);

            if (batch.Count == 0) break;
            lastId = batch[^1].Id;

            var targets = new Dictionary<int, List<long>>(); // NormId → ссылки на неё
            var members = new List<CrossReference>();        // нормы внутри диапазонов
            var trimmed = new List<(long Id, string RawText, string Name)>(); // «Gesetz über …»: лишние слова после названия
            var foreign = new List<long>();                                   // «Artikel N» из закона без статей (D34)
            var chained = new List<(long Id, string? Abbreviation, string? Name)>(); // «… oder nach § N des X» (D34)
            foreach (var r in batch)
            {
                int targetLawId;
                var rawText = r.RawText;
                var lawName = r.TargetLawName;
                (long Id, string RawText, string Name)? pendingTrim = null;
                if (r.TargetLawAbbreviation is { } abbreviation)
                {
                    if (!byAbbreviation.TryGetValue(ReferenceExtractor.NormalizeAbbreviation(abbreviation), out targetLawId))
                    {
                        // Акт ЕС или международный договор по сокращению (DSGVO, CRR, AEUV …) — внешняя ссылка (D34)
                        if (IsForeignAbbreviation(abbreviation)) foreign.Add(r.Id);
                        continue; // закона нет в базе (или это не закон) — оставляем на потом
                    }
                }
                else if (r.TargetLawName is { } name)
                {
                    if (ReferenceExtractor.SgbBookNumber(name) is { } book)
                    {
                        if (!sgbLaws.Contains(r.SourceLawId) || !byAbbreviation.TryGetValue($"SGB{book}", out targetLawId))
                            continue;
                    }
                    else if (!byName.TryGetValue(ReferenceExtractor.LawNameKey(name), out targetLawId))
                    {
                        // «des Gesetzes über Ordnungswidrigkeiten anzuwenden»: разбор взял слова до знака препинания —
                        // название закона — самое длинное начало, совпавшее с законом в базе
                        if (MatchNamePrefix(name, byName) is not { } prefix) continue;
                        targetLawId = prefix.LawId;
                        lawName = prefix.Name;
                        if (rawText.EndsWith(name, StringComparison.Ordinal))
                            rawText = rawText[..^name.Length] + prefix.Name;
                        pendingTrim = (r.Id, rawText, lawName);
                    }
                }
                else
                {
                    targetLawId = r.SourceLawId;
                }

                if (!normsByLaw.TryGetValue(targetLawId, out var norms))
                {
                    norms = await LoadNormNumbersAsync(targetLawId, ct);
                    normsByLaw[targetLawId] = norms;
                }

                var kind = r.TargetKind is NormKind.Article or NormKind.Annex ? r.TargetKind : NormKind.Section;   // приложения — D45c
                if (IsForeignArticle(kind, r.TargetLawAbbreviation is null && r.TargetLawName is null, norms.InOrder(NormKind.Article).Any()))
                {
                    foreign.Add(r.Id);
                    continue;
                }
                if (!norms.ByNumber.TryGetValue((kind, r.TargetNormNumber), out var target))
                {
                    // Нет в своём законе, а дальше «oder nach § … des X» — ищем в законе X (D34)
                    if (r.TargetLawAbbreviation is null && r.TargetLawName is null
                        && await ChainedTargetAsync(r.SourceSubsectionId, r.RawText, kind, r.TargetNormNumber, byAbbreviation, byName, sgbLaws,
                            r.SourceLawId, normsByLaw, ct) is { } chainedTarget)
                    {
                        if (!targets.TryGetValue(chainedTarget.NormId, out var chainedList)) targets[chainedTarget.NormId] = chainedList = [];
                        chainedList.Add(r.Id);
                        chained.Add((r.Id, chainedTarget.Abbreviation, chainedTarget.Name));
                    }
                    continue;
                }

                if (!targets.TryGetValue(target.Id, out var list)) targets[target.Id] = list = [];
                list.Add(r.Id);
                if (pendingTrim is { } t) trimmed.Add(t);

                // "§§ 535 bis 548": конец распознан — добавляем нормы между концами по порядку в законе
                if (r.RangeStartNumber is { } startNumber
                    && norms.ByNumber.TryGetValue((kind, startNumber), out var start)
                    && start.Order < target.Order)
                {
                    var inside = norms.InOrder(kind)
                        .Where(n => n.Order > start.Order && n.Order < target.Order)
                        .ToList();
                    if (inside.Count > MaxRangeMembers)
                    {
                        logger.LogWarning("Диапазон «{Raw}» слишком велик ({Count} норм) — не разворачивается", r.RawText, inside.Count);
                        continue;
                    }
                    members.AddRange(inside.Select(n => new CrossReference
                    {
                        SourceSubsectionId = r.SourceSubsectionId,
                        RawText = rawText,
                        TargetKind = kind,
                        TargetLawAbbreviation = r.TargetLawAbbreviation,
                        TargetLawName = lawName,
                        TargetNormNumber = n.Number,
                        TargetNormId = n.Id,
                        IsRangeMember = true,
                    }));
                }
            }

            foreach (var (normId, ids) in targets)
            {
                resolved += await db.CrossReferences
                    .Where(r => ids.Contains(r.Id))
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.TargetNormId, normId), ct);
            }

            // Текст ссылки — до конца названия: на сайте ссылкой станет «§ 30 … des Gesetzes über Ordnungswidrigkeiten»,
            // а не следующее слово предложения
            foreach (var (refId, raw, trimmedName) in trimmed)
            {
                await db.CrossReferences.Where(c => c.Id == refId)
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.RawText, raw).SetProperty(c => c.TargetLawName, trimmedName), ct);
            }

            // Ссылка из цепочки получает закон следующего звена — на сайте видно, куда она ведёт
            foreach (var (refId, abbreviation, name) in chained)
                await db.CrossReferences.Where(c => c.Id == refId)
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.TargetLawAbbreviation, abbreviation).SetProperty(c => c.TargetLawName, name), ct);

            foreach (var chunk in foreign.Chunk(2000))
                external += await db.CrossReferences.Where(c => chunk.Contains(c.Id))
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsExternal, true), ct);

            if (members.Count > 0)
            {
                db.CrossReferences.AddRange(members);
                await db.SaveChangesAsync(ct);
                db.ChangeTracker.Clear();
                rangeMembers += members.Count;
            }
        }

        resolved += await ResolveEuActsAsync(sourceLawId, byAbbreviation, ct);

        if (resolved > 0)
            logger.LogInformation("Распознано ссылок между нормами: {Count}, из диапазонов добавлено: {Members}", resolved, rangeMembers);
        if (external > 0)
            logger.LogInformation("Ссылок помечено внешними («Artikel N» из законов без статей, акты ЕС и договоры по сокращению): {Count}", external);
        return resolved;
    }

    /// <summary>
    /// Ссылки на регламенты ЕС с номером акта («Artikel 36 der Verordnung (EU) 2024/1348», D45): остаются внешними
    /// (<see cref="CrossReference.IsExternal"/> — не немецкое право; проверка консультации их пропускает), но если акт
    /// загружен с EUR-Lex, ссылка связывается с его статьёй. Акта или статьи нет — ссылка остаётся без цели.
    /// </summary>
    private async Task<int> ResolveEuActsAsync(int? sourceLawId, Dictionary<string, int> byAbbreviation, CancellationToken ct)
    {
        var query = db.CrossReferences.Where(r => r.TargetNormId == null && r.IsExternal && r.TargetLawAbbreviation != null);
        if (sourceLawId is { } id) query = query.Where(r => r.SourceSubsection.NormVersion.Norm.LawId == id);
        var refs = await query.Select(r => new { r.Id, r.TargetLawAbbreviation, r.TargetNormNumber }).ToListAsync(ct);
        var resolved = 0;
        foreach (var group in refs.GroupBy(r => ReferenceExtractor.NormalizeAbbreviation(r.TargetLawAbbreviation!)))
        {
            if (!byAbbreviation.TryGetValue(group.Key, out var lawId)) continue;
            var norms = await LoadNormNumbersAsync(lawId, ct);
            foreach (var byTarget in group.GroupBy(r => r.TargetNormNumber))
            {
                if (!norms.ByNumber.TryGetValue((NormKind.Article, byTarget.Key), out var target)) continue;
                var ids = byTarget.Select(r => r.Id).ToList();
                resolved += await db.CrossReferences.Where(c => ids.Contains(c.Id))
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.TargetNormId, target.Id), ct);
            }
        }
        return resolved;
    }

    /// <summary>
    /// «Artikel N» без закона, а в своём законе статей нет (только §) — это ссылка на другой акт (D34): так пишут о
    /// регламентах и директивах ЕС («entgegen Artikel 4 … in Verbindung mit Artikel 6 der Verordnung (EU) Nr. 995/2010»).
    /// </summary>
    public static bool IsForeignArticle(NormKind kind, bool withoutLaw, bool lawHasArticles) =>
        kind == NormKind.Article && withoutLaw && !lawHasArticles;

    /// <summary>
    /// Норма из закона следующего звена цепочки (D34): текст абзаца после ссылки — «oder nach § 172 … des Sechsten Buches
    /// Sozialgesetzbuch» → закон SGB 6, номер ищется там. null — оборота нет, закон не найден или номера в нём нет.
    /// </summary>
    private async Task<(int NormId, string? Abbreviation, string? Name)?> ChainedTargetAsync(long subsectionId, string rawText, NormKind kind,
        string number, Dictionary<string, int> byAbbreviation, Dictionary<string, int> byName, HashSet<int> sgbLaws, int sourceLawId,
        Dictionary<int, LawNorms> normsByLaw, CancellationToken ct)
    {
        var text = await db.Subsections.Where(s => s.Id == subsectionId).Select(s => s.Text).FirstOrDefaultAsync(ct);
        if (text is null) return null;
        var at = text.IndexOf(rawText, StringComparison.Ordinal);
        if (at < 0) return null;
        var after = text.Substring(at + rawText.Length, Math.Min(800, text.Length - at - rawText.Length));
        if (ReferenceExtractor.LawOfFollowingChain(after) is not { } law) return null;

        int lawId;
        if (law.Abbreviation is { } abbreviation)
        {
            if (!byAbbreviation.TryGetValue(ReferenceExtractor.NormalizeAbbreviation(abbreviation), out lawId)) return null;
        }
        else if (law.Name is { } name)
        {
            if (ReferenceExtractor.SgbBookNumber(name) is { } book)
            {
                if (!sgbLaws.Contains(sourceLawId) || !byAbbreviation.TryGetValue($"SGB{book}", out lawId)) return null;
            }
            else if (!byName.TryGetValue(ReferenceExtractor.LawNameKey(name), out lawId)) return null;
        }
        else return null;
        if (lawId == sourceLawId) return null;

        if (!normsByLaw.TryGetValue(lawId, out var norms))
        {
            norms = await LoadNormNumbersAsync(lawId, ct);
            normsByLaw[lawId] = norms;
        }
        return norms.ByNumber.TryGetValue((kind, number), out var target) ? (target.Id, law.Abbreviation, law.Name) : null;
    }

    /// <summary>Сокращения актов ЕС и международных договоров — не федеральное право Германии (D34).</summary>
    private static readonly HashSet<string> ForeignAbbreviations =
        ["DSGVO", "DS-GVO", "CRR", "AEUV", "EUV", "EMRK", "BEPS-MLI", "EUGVVO", "EUERBVO", "BRÜSSEL-IA-VO", "ROM-I-VO", "ROM-II-VO"];

    public static bool IsForeignAbbreviation(string abbreviation) =>
        ForeignAbbreviations.Contains(ReferenceExtractor.NormalizeAbbreviation(abbreviation));

    private async Task<(Dictionary<string, int> ByAbbreviation, Dictionary<string, int> ByName, HashSet<int> SgbLaws)> LoadLawIndexAsync(CancellationToken ct)
    {
        var laws = await db.Laws
            .OrderBy(l => l.Id)
            .Select(l => new { l.Id, l.Abbreviation, l.OfficialAbbreviation, l.Title, l.ShortTitle })
            .ToListAsync(ct);

        var byAbbreviation = new Dictionary<string, int>();
        var byName = new Dictionary<string, int>();
        var ambiguous = new HashSet<string>();
        var sgbLaws = new HashSet<int>();

        foreach (var l in laws)
        {
            var abbreviation = ReferenceExtractor.NormalizeAbbreviation(l.Abbreviation);
            byAbbreviation.TryAdd(abbreviation, l.Id);
            if (abbreviation.Length > 3 && abbreviation.StartsWith("SGB", StringComparison.Ordinal) && char.IsDigit(abbreviation[3]))
                sgbLaws.Add(l.Id);
            if (l.OfficialAbbreviation is { } official)
                byAbbreviation.TryAdd(ReferenceExtractor.NormalizeAbbreviation(official), l.Id);

            foreach (var key in NameKeys(l.Title, l.ShortTitle))
            {
                if (GenericNameKeys.Contains(key) || ambiguous.Contains(key)) continue;
                if (byName.TryGetValue(key, out var other) && other != l.Id)
                {
                    // Одно название у двух законов — не угадываем
                    byName.Remove(key);
                    ambiguous.Add(key);
                    continue;
                }
                byName[key] = l.Id;
            }
        }

        return (byAbbreviation, byName, sgbLaws);
    }

    /// <summary>
    /// Ключи для поиска по названию: полное и краткое название, а также их начало до
    /// "für/über/zur/zum/(", потому что в тексте пишут "des Grundgesetzes", а не полное
    /// "Grundgesetz für die Bundesrepublik Deutschland".
    /// </summary>
    private static IEnumerable<string> NameKeys(string title, string? shortTitle)
    {
        foreach (var name in new[] { title, shortTitle })
        {
            if (string.IsNullOrWhiteSpace(name)) continue;
            yield return ReferenceExtractor.LawNameKey(name);

            var head = name;
            foreach (var stop in new[] { "(", " - ", " – " })
            {
                var cut = head.IndexOf(stop, StringComparison.Ordinal);
                if (cut > 0) head = head[..cut];
            }
            foreach (var separator in new[] { " für ", " über ", " zur ", " zum ", " vom " })
            {
                var i = head.IndexOf(separator, StringComparison.OrdinalIgnoreCase);
                if (i > 0) head = head[..i];
            }
            yield return ReferenceExtractor.LawNameKey(head);
        }
    }

    /// <summary>
    /// Самое длинное начало названия (не короче трёх слов: «Gesetz über X»), совпавшее с названием закона в базе.
    /// null — ни одно не совпало.
    /// </summary>
    public static (int LawId, string Name)? MatchNamePrefix(string name, IReadOnlyDictionary<string, int> byName)
    {
        var words = WordRegex().Matches(name);
        for (var k = words.Count; k >= 3; k--)
        {
            var candidate = name[..(words[k - 1].Index + words[k - 1].Length)];
            var key = ReferenceExtractor.LawNameKey(candidate);
            if (!GenericNameKeys.Contains(key) && byName.TryGetValue(key, out var lawId)) return (lawId, candidate);
        }
        return null;
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"[\p{L}\-]+")]
    private static partial System.Text.RegularExpressions.Regex WordRegex();

    private async Task<LawNorms> LoadNormNumbersAsync(int lawId, CancellationToken ct)
    {
        var norms = await db.Norms
            .Where(n => n.LawId == lawId && n.Number != null
                && (n.Kind == NormKind.Section || n.Kind == NormKind.Article || n.Kind == NormKind.Annex))
            .OrderBy(n => n.Order)
            .Select(n => new NormEntry(n.Id, n.Kind, n.Number!, n.Order))
            .ToListAsync(ct);
        return new LawNorms(norms);
    }

    /// <summary>Самый большой диапазон, который разворачивается ("§§ 1 bis 2385" — нет).</summary>
    private const int MaxRangeMembers = 300;

    private sealed record NormEntry(int Id, NormKind Kind, string Number, int Order);

    /// <summary>Параграфы и статьи закона: по номеру и по порядку в законе.</summary>
    private sealed class LawNorms(List<NormEntry> ordered)
    {
        public Dictionary<(NormKind, string), NormEntry> ByNumber { get; } = ordered
            .GroupBy(n => (n.Kind, n.Number))
            .ToDictionary(g => g.Key, g => g.First());

        public IEnumerable<NormEntry> InOrder(NormKind kind) => ordered.Where(n => n.Kind == kind);
    }
}
