using System.Security.Cryptography;
using System.Text;
using GesetzPortal.Infrastructure.Learning;

/// <summary>
/// Ежемесячная проверка PDF BAMF (решение владельца 04.11.2026, E2): новый PDF против каталога вопросов.
///   dotnet run --project tools/GesetzPortal.Eval -- einbtest-check &lt;bamf.pdf&gt; &lt;bamf.txt&gt; &lt;отчёт.md&gt;
/// bamf.txt — `pdftotext -enc UTF-8 bamf.pdf bamf.txt`. Код выхода: 0 — PDF тот же (SHA-256 совпал) или текст без
/// отличий; 3 — есть отличия (отчёт для владельца в &lt;отчёт.md&gt;). Базы данных не нужно.
/// </summary>
internal static class EinbTestCheck
{
    public static int Run(string pdfPath, string textPath, string reportPath)
    {
        var catalog = EinbuergerungstestCatalog.Load();
        var sha = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(pdfPath)));
        if (sha == catalog.Meta.BamfSha256)
        {
            Console.WriteLine($"PDF BAMF не изменился (SHA-256 {sha[..12]}…, Stand {catalog.Meta.BamfStand}).");
            return 0;
        }

        var text = File.ReadAllText(textPath);
        var stand = System.Text.RegularExpressions.Regex.Match(text, @"Stand:\s*([0-9.]+)").Groups[1].Value;
        var parsed = BamfCatalogText.Parse(text);
        var differences = BamfCatalogText.CompareFingerprints(catalog.Questions,
            catalog.Meta.BamfFingerprints ?? new Dictionary<string, string>(), parsed);

        var md = new StringBuilder();
        md.AppendLine("# Новая версия PDF BAMF «Gesamtfragenkatalog»").AppendLine();
        md.AppendLine($"- Адрес: {catalog.Meta.BamfUrl}");
        md.AppendLine($"- В каталоге сайта: Stand {catalog.Meta.BamfStand}, SHA-256 `{catalog.Meta.BamfSha256}`");
        md.AppendLine($"- Сейчас: Stand {(stand.Length > 0 ? stand : "не найден")}, SHA-256 `{sha}`");
        md.AppendLine($"- Вопросов в новом PDF: {parsed.Count}; отличий от каталога: {differences.Count}").AppendLine();
        if (differences.Count == 0)
            md.AppendLine("Файл изменился, но тексты вопросов и ответов те же (после выравнивания кавычек и пробелов).");
        else
        {
            md.AppendLine("«geändert» — вопрос в новом PDF изменился по сравнению с прошлой версией PDF (по отпечаткам). " +
                "«Наш каталог» — текст сайта (Anlage 1 EinbTestV), «Новый PDF BAMF» — дословно из нового PDF.").AppendLine();
            md.AppendLine("| Вопрос | Часть | Наш каталог | Новый PDF BAMF |").AppendLine("|---|---|---|---|");
            foreach (var d in differences)
                md.AppendLine($"| {d.Id} | {d.Part} | {Cell(d.Ours)} | {Cell(d.Bamf)} |");
        }
        md.AppendLine().AppendLine("Что делать: Claude Code пересобирает каталог (`tools/einbtest/build-catalog.py`), проверяет " +
            "ответы и объяснения изменённых вопросов, владелец решает, когда обновить сайт.");
        File.WriteAllText(reportPath, md.ToString());
        Console.WriteLine($"PDF BAMF изменился: Stand {stand}, отличий {differences.Count}. Отчёт: {reportPath}");
        return differences.Count == 0 ? 0 : 3;
    }

    private static string Cell(string? s) => s is null ? "—" : s.Replace("|", "\\|").Replace("\n", " ");
}
