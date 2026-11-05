using GesetzPortal.Core.Laws;

namespace GesetzPortal.Infrastructure.Gii;

/// <summary>
/// Справочник законов: какие входят в проверенное ядро для консультаций и к какой отрасли
/// относятся. Адреса (slug) сверены с gesetze-im-internet.de.
/// </summary>
public static class LawCatalog
{
    /// <summary>Ядро первой волны: законы, по которым консультация тестируется в первую очередь.</summary>
    public static readonly IReadOnlyList<string> ConsultationCore =
    [
        "gg",            // Grundgesetz
        "bgb",           // Bürgerliches Gesetzbuch
        "stgb",          // Strafgesetzbuch
        "zpo",           // Zivilprozessordnung
        "stpo",          // Strafprozessordnung
        "hgb",           // Handelsgesetzbuch
        "aufenthg_2004", // Aufenthaltsgesetz
        "asylvfg_1992",  // Asylgesetz
        "stag",          // Staatsangehörigkeitsgesetz
        "sgb_2",         // SGB II — Grundsicherungsgeld (до 01.07.2026 — Bürgergeld)
        "sgb_12",        // SGB XII — Sozialhilfe
        "kschg",         // Kündigungsschutzgesetz
        "burlg",         // Bundesurlaubsgesetz
        "tzbfg",         // Teilzeit- und Befristungsgesetz
        "estg",          // Einkommensteuergesetz
        "vwvfg",         // Verwaltungsverfahrensgesetz
        "vwgo",          // Verwaltungsgerichtsordnung
        // Добавлены по вопросам владельца (01.11.2026): штрафы, пособия просителей убежища
        "asylblg",       // Asylbewerberleistungsgesetz
        "owig_1968",     // Gesetz über Ordnungswidrigkeiten
        "stvo_2013",     // Straßenverkehrs-Ordnung
        "bkatv_2013",    // Bußgeldkatalog-Verordnung
        "befbedv",       // Beförderungsbedingungen Straßenbahn, Obus, Linienbus (erhöhtes Beförderungsentgelt)
    ];

    /// <summary>
    /// «Главные законы» вверху списка законов (решение Q17) — адреса на сайте (<see cref="Law.Slug"/>): законы ядра
    /// и самые нужные читателю кодексы. Порядок — порядок показа.
    /// </summary>
    public static readonly IReadOnlyList<string> MainLaws =
    [
        "gg", "bgb", "hgb", "stgb", "owig", "zpo", "stpo", "vwvfg", "vwgo", "gvg", "famfg", "inso",
        "sgb-i", "sgb-ii", "sgb-iii", "sgb-v", "sgb-vi", "sgb-xii", "kschg", "burlg", "tzbfg", "arbzg", "milog", "betrvg",
        "estg", "ao", "ustg", "aufenthg", "asylg", "stag", "stvg", "stvo", "bdsg", "beeg", "gmbhg", "aktg",
    ];

    private static readonly HashSet<string> CoreSet = new(ConsultationCore, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, LegalArea> AreaByAbbreviation = new(StringComparer.OrdinalIgnoreCase)
    {
        ["GG"] = LegalArea.Constitutional,
        ["BVerfGG"] = LegalArea.Constitutional,
        ["BGB"] = LegalArea.Civil,
        ["EGBGB"] = LegalArea.Civil,
        ["WEG"] = LegalArea.Civil,
        ["HGB"] = LegalArea.Commercial,
        ["GmbHG"] = LegalArea.Commercial,
        ["AktG"] = LegalArea.Commercial,
        ["KSchG"] = LegalArea.Labour,
        ["BUrlG"] = LegalArea.Labour,
        ["TzBfG"] = LegalArea.Labour,
        ["ArbZG"] = LegalArea.Labour,
        ["BetrVG"] = LegalArea.Labour,
        ["MiLoG"] = LegalArea.Labour,
        ["StGB"] = LegalArea.Criminal,
        ["BtMG"] = LegalArea.Criminal,
        ["OWiG"] = LegalArea.Criminal,
        ["VwVfG"] = LegalArea.Administrative,
        ["StVO"] = LegalArea.Transport,
        ["BKatV"] = LegalArea.Transport,
        ["BefBedV"] = LegalArea.Transport,
        ["AufenthG"] = LegalArea.Migration,
        ["AsylG"] = LegalArea.Migration,
        ["StAG"] = LegalArea.Migration,
        ["FreizügG/EU"] = LegalArea.Migration,
        // Регламенты ЕС об убежище (EUR-Lex, проба импорта D45)
        ["VO (EU) 2024/1347"] = LegalArea.Migration,
        ["VO (EU) 2024/1348"] = LegalArea.Migration,
        ["VO (EU) 2024/1351"] = LegalArea.Migration,
        ["RL (EU) 2024/1346"] = LegalArea.Migration,
        ["VO (EU) 2024/1349"] = LegalArea.Migration,
        ["VO (EU) 2024/1356"] = LegalArea.Migration,
        ["VO (EU) 2024/1358"] = LegalArea.Migration,
        ["VO (EU) 2024/1350"] = LegalArea.Migration,
        ["SGB 1"] = LegalArea.Social,
        ["SGB 2"] = LegalArea.Social,
        ["SGB 3"] = LegalArea.Social,
        ["SGB 5"] = LegalArea.Social,
        ["SGB 6"] = LegalArea.Social,
        ["SGB 10"] = LegalArea.Social,
        ["SGB 12"] = LegalArea.Social,
        ["BEEG"] = LegalArea.Social,
        ["AsylbLG"] = LegalArea.Social,
        ["BKGG"] = LegalArea.Social,
        ["EStG"] = LegalArea.Tax,
        ["AO"] = LegalArea.Tax,
        ["UStG"] = LegalArea.Tax,
        ["ZPO"] = LegalArea.Procedure,
        ["StPO"] = LegalArea.Procedure,
        ["VwGO"] = LegalArea.Procedure,
        ["SGG"] = LegalArea.Procedure,
        ["ArbGG"] = LegalArea.Procedure,
        ["FamFG"] = LegalArea.Procedure,
    };

    public static bool IsConsultationCore(string slug) => CoreSet.Contains(slug);

    /// <summary>
    /// Отрасль по первому известному сокращению. Передавать сначала официальное (amtabk: "AsylG"),
    /// потом юридическое (jurabk: "AsylVfG 1992") — у юридического бывает год.
    /// </summary>
    public static LegalArea AreaFor(params string?[] abbreviations)
    {
        foreach (var a in abbreviations)
            if (a is not null && AreaByAbbreviation.TryGetValue(a.Trim(), out var area)) return area;
        return LegalArea.Unclassified;
    }
}
