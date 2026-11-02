using System.Diagnostics;
using System.Text;
using GesetzPortal.Ai.Consultation;
using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Areas;
using GesetzPortal.Infrastructure.Gii;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Eval;

/// <summary>
/// Отрасли для всех законов (решение Q18): справочник → явный признак в названии → постановление наследует отрасль
/// закона-основания → локальная модель (gemma, «не проверено»). Результат — файл law-areas.json (по строке на закон).
/// Записи «Model» и «Reviewed» из прежнего файла сохраняются (модель второй раз не спрашивается, проверку человека не
/// трогаем), правила пересчитываются. Файл сохраняется каждые 25 законов — прерванный расчёт продолжается.
/// </summary>
public sealed class AreaClassifier(GesetzPortalDbContext db, IChatModel model)
{
    public const string System = """
        You sort German federal laws and ordinances into areas of law for the navigation of a legal information website.
        Choose exactly ONE area by the main subject matter of the act (what it regulates, not who issued it).
        International treaties and acts of approval (Vertragsgesetz, Abkommen) — by the subject of the treaty.
        Amending acts (Änderungsgesetz) — by the subject of the act they amend.

        Areas (code — meaning — typical acts):
        Constitutional — constitution and state organisation: Grundgesetz, Bundestag, Bundesrat, elections, parties, Bundesverfassungsgericht, Bundespräsident, federal ministers, flags and state symbols
        Administrative — general administration, civil service and Beamte, police and security authorities, intelligence, data protection, registration and ID cards, building and planning law, statistics, disaster protection, public procurement
        Procedure — courts and court procedure: ZPO, StPO, VwGO, GVG, FamFG, court costs, lawyers, notaries, justice administration
        Civil — civil law: contracts, tenancy, family, inheritance, property, consumer protection, liability
        Commercial — commercial and company law, insolvency, unfair competition, patents, trademarks, designs
        Labour — employment law, occupational safety, working time, collective agreements, minimum wage, works councils
        Social — social security and benefits: Sozialgesetzbuch, pensions, health and care insurance, unemployment benefits, child benefit, parental benefit, student grants (BAföG), war victims, disability
        Tax — taxes, customs, duties, public budget and federal finances, financial administration
        Finance — banks, capital markets, securities, private insurance supervision, currency, coins, Bundesbank
        Criminal — criminal law, administrative offences (Ordnungswidrigkeiten), prisons, narcotics offences, international criminal law
        Migration — residence, asylum, citizenship, integration, free movement, expellees
        Economy — trade and crafts, energy, competition and cartels, foreign trade, telecommunications, post, mining, weights and measures, economic promotion, prices
        Transport — road traffic, driving licences, vehicles, railways, aviation, shipping, waterways, freight and passenger transport
        Environment — environment, nature conservation, emissions, waste, water, climate, nuclear safety and radiation protection, agriculture, forestry, hunting, fishing, animal welfare, animal diseases, plant protection
        Health — health care, medical professions, pharmaceuticals, medical devices, hospitals, infection protection, food and feed safety, chemicals
        Education — schools, universities, vocational training (Ausbildungsordnungen), science and research, culture, monuments, copyright, media, broadcasting, press, sport, churches
        Defence — Bundeswehr, soldiers, military service, defence, foreign armed forces, civil defence

        Answer with exactly two lines and nothing else:
        AREA: <code>
        SURE: yes|no
        Write "SURE: no" if the act does not clearly belong to one area.
        """;

    private static readonly LegalArea[] Codes = Enum.GetValues<LegalArea>().Where(a => a != LegalArea.Unclassified).ToArray();

    private sealed record LawInfo(int Id, string Slug, string Abbreviation, string? OfficialAbbreviation, string Title, string? ShortTitle, LawKind Kind);

    public sealed record Result(LegalArea Area, bool Sure, string Raw);

    /// <param name="onlyCatalog">Проверка: спросить модель только о законах справочника и сравнить с ручной разметкой.</param>
    public async Task RunAsync(string file, bool onlyCatalog, int limit, CancellationToken ct)
    {
        var laws = await db.Laws.AsNoTracking()
            .Select(l => new LawInfo(l.Id, l.Slug, l.Abbreviation, l.OfficialAbbreviation, l.Title, l.ShortTitle, l.Kind))
            .ToListAsync(ct);
        var catalog = laws.ToDictionary(l => l.Id, l => LawCatalog.AreaFor(l.OfficialAbbreviation, l.Abbreviation));

        if (onlyCatalog)
        {
            await CheckCatalogAsync(laws.Where(l => catalog[l.Id] != LegalArea.Unclassified).ToList(), catalog, ct);
            return;
        }

        var previous = File.Exists(file)
            ? LawAreaSync.Parse(new MemoryStream(await File.ReadAllBytesAsync(file, ct))).ToDictionary(e => e.Law, StringComparer.OrdinalIgnoreCase)
            : [];
        var parents = await LawAreaSync.ParentLawsAsync(db, ct);
        var byId = laws.ToDictionary(l => l.Id);

        // Итоговая отрасль закона в этом прогоне (для наследования постановлениями)
        var assigned = new Dictionary<int, LegalArea>();
        foreach (var l in laws.Where(l => catalog[l.Id] != LegalArea.Unclassified)) assigned[l.Id] = catalog[l.Id];

        var entries = new Dictionary<string, LawAreaFileEntry>(StringComparer.OrdinalIgnoreCase);
        var stats = new Dictionary<LegalAreaSource, int>();
        var asked = 0;
        var stopwatch = Stopwatch.StartNew();

        // Сначала законы и прочие акты, потом постановления: им нужна отрасль закона-основания
        var order = laws.Where(l => catalog[l.Id] == LegalArea.Unclassified)
            .OrderBy(l => l.Kind == LawKind.Ordinance ? 1 : 0).ThenBy(l => l.Slug, StringComparer.Ordinal).ToList();
        foreach (var law in order)
        {
            ct.ThrowIfCancellationRequested();
            previous.TryGetValue(law.Slug, out var old);
            LawAreaFileEntry entry;
            // Название раньше закона-основания: учебные постановления — «Bildung», на каком бы законе (BBiG или HwO)
            // они ни основаны (выборка 02.11.2026)
            if (old is { Source: LegalAreaSource.Reviewed })
                entry = old;
            else if (LawAreaRules.AreaFromTitle(law.Title, law.ShortTitle) is { } titleArea)
                entry = new(law.Slug, titleArea, LegalAreaSource.TitleRule);
            else if (law.Kind == LawKind.Ordinance && parents.TryGetValue(law.Id, out var parentId)
                     && assigned.TryGetValue(parentId, out var parentArea) && parentArea != LegalArea.Unclassified)
                entry = new(law.Slug, parentArea, LegalAreaSource.ParentLaw, byId[parentId].Slug);
            else if (old is { Source: LegalAreaSource.Model })
                entry = old;
            else if (limit > 0 && asked >= limit)
                continue;
            else
            {
                var result = await ClassifyAsync(law.Id, ct);
                asked++;
                entry = result.Sure
                    ? new(law.Slug, result.Area, LegalAreaSource.Model)
                    : new(law.Slug, LegalArea.Unclassified, LegalAreaSource.Model, $"unsure: {result.Area}");
                if (asked % 25 == 0)
                {
                    await WriteAsync(file, previous, entries);
                    Console.WriteLine($"{DateTime.Now:HH:mm:ss} модель: {asked}, {stopwatch.Elapsed.TotalSeconds / asked:F1} с на закон");
                }
            }
            entries[law.Slug] = entry;
            if (entry.Area != LegalArea.Unclassified) assigned[law.Id] = entry.Area;
            stats[entry.Source] = stats.GetValueOrDefault(entry.Source) + 1;
        }

        await WriteAsync(file, previous, entries);
        Console.WriteLine($"Готово за {stopwatch.Elapsed.TotalMinutes:F0} мин. Справочник: {laws.Count - order.Count}; " +
            string.Join(", ", stats.Select(s => $"{s.Key}: {s.Value}")) + $"; спрошено модель: {asked}; " +
            $"«не уверена»: {entries.Values.Count(e => e.Area == LegalArea.Unclassified)}");
    }

    /// <summary>Записи этого прогона и записи прежнего файла, до которых прогон не дошёл (по ограничению).</summary>
    private static async Task WriteAsync(string file, Dictionary<string, LawAreaFileEntry> previous, Dictionary<string, LawAreaFileEntry> entries)
    {
        var all = new Dictionary<string, LawAreaFileEntry>(previous, StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in entries) all[k] = v;
        await File.WriteAllTextAsync(file, LawAreaSync.Serialize(all.Values), new UTF8Encoding(false));
    }

    private async Task CheckCatalogAsync(List<LawInfo> laws, Dictionary<int, LegalArea> catalog, CancellationToken ct)
    {
        var same = 0;
        var report = new StringBuilder("| Закон | Справочник | Модель | Уверена | Правило по названию |\n|---|---|---|---|---|\n");
        foreach (var law in laws.OrderBy(l => l.Slug))
        {
            var result = await ClassifyAsync(law.Id, ct);
            var rule = LawAreaRules.AreaFromTitle(law.Title, law.ShortTitle);
            if (result.Area == catalog[law.Id]) same++;
            report.AppendLine($"| {law.Slug} | {catalog[law.Id]} | {result.Area}{(result.Area == catalog[law.Id] ? "" : " ✗")} | " +
                $"{(result.Sure ? "да" : "нет")} | {rule?.ToString() ?? "—"}{(rule is { } r && r != catalog[law.Id] ? " ✗" : "")} |");
        }
        Console.WriteLine(report);
        Console.WriteLine($"Совпало с ручной разметкой: {same} из {laws.Count}.");
    }

    /// <summary>Спросить модель об отрасли закона: название, оглавление верхнего уровня и начало первой нормы.</summary>
    public async Task<Result> ClassifyAsync(int lawId, CancellationToken ct)
    {
        var law = await db.Laws.AsNoTracking().Where(l => l.Id == lawId)
            .Select(l => new { l.Abbreviation, l.OfficialAbbreviation, l.Title, l.ShortTitle, l.Kind })
            .SingleAsync(ct);
        var headings = await db.StructureNodes.AsNoTracking()
            .Where(n => n.LawId == lawId && n.ParentId == null && n.Title != null)
            .OrderBy(n => n.Order).Select(n => n.Designation + " " + n.Title).Take(12).ToListAsync(ct);
        var firstText = await db.Subsections.AsNoTracking()
            .Where(s => s.NormVersion.Norm.LawId == lawId && s.NormVersion.ValidTo == null
                && s.NormVersion.Norm.Kind != NormKind.Annex)
            .OrderBy(s => s.NormVersion.Norm.Order).ThenBy(s => s.Order)
            .Select(s => s.Text).Take(3).ToListAsync(ct);

        var user = new StringBuilder();
        user.AppendLine($"Kind: {law.Kind switch { LawKind.Law => "Gesetz", LawKind.Ordinance => "Verordnung", _ => "sonstiger Rechtsakt" }}");
        user.AppendLine($"Abbreviation: {law.OfficialAbbreviation ?? law.Abbreviation}");
        user.AppendLine($"Title: {law.Title}");
        if (law.ShortTitle is { } s) user.AppendLine($"Short title: {s}");
        if (headings.Count > 0) user.AppendLine("Top-level headings: " + string.Join("; ", headings));
        var text = string.Join(" ", firstText).ReplaceLineEndings(" ");
        if (text.Length > 0) user.AppendLine("Beginning of the text: " + (text.Length > 900 ? text[..900] + " …" : text));

        var reply = await model.CompleteAsync(System, user.ToString(), ct);
        return Parse(reply.Text);
    }

    public static Result Parse(string text)
    {
        var area = LegalArea.Unclassified;
        var sure = false;
        foreach (var line in text.Split('\n'))
        {
            var t = line.Trim().TrimStart('*', '-', ' ');
            if (t.StartsWith("AREA:", StringComparison.OrdinalIgnoreCase))
            {
                var code = t[5..].Trim().Trim('*', '.', '"', '`', ' ');
                area = Codes.FirstOrDefault(c => string.Equals(c.ToString(), code, StringComparison.OrdinalIgnoreCase));
            }
            else if (t.StartsWith("SURE:", StringComparison.OrdinalIgnoreCase))
                sure = t[5..].Trim().StartsWith("yes", StringComparison.OrdinalIgnoreCase);
        }
        // Неизвестный код — как «не уверена»
        return new Result(area, sure && area != LegalArea.Unclassified, text.Trim());
    }
}
