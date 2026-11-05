using GesetzPortal.Infrastructure.Gii;

namespace GesetzPortal.Infrastructure.EurLex;

/// <summary>Изменение или исправление в шапке сводной редакции: «M1» → 32026R0463, «C1» → 32024R1348R(01).</summary>
public sealed record EurLexModifier(string Marker, string Celex)
{
    public bool IsCorrigendum => Celex.Contains("R(", StringComparison.Ordinal) || Celex.Contains("L(", StringComparison.Ordinal)
        || Marker.StartsWith('C');

    /// <summary>«32026R0463» → «VO (EU) 2026/463»; исправление — «Berichtigung (32024R1348R(01))».</summary>
    public string Name => IsCorrigendum ? $"Berichtigung ({Celex})" : EurLexCelex.Abbreviation(Celex) ?? Celex;
}

/// <summary>Разобранный документ ЕС (D45b): закон для импорта и сведения о редакции.</summary>
/// <param name="ConsolidationDate">Дата сводной редакции («27.02.2026»); null — исходная публикация.</param>
public sealed record EurLexDocument(GiiLaw Law, bool IsConsolidated, string? ConsolidationDate, IReadOnlyList<EurLexModifier> Modifiers)
{
    /// <summary>Строка «Stand» для карточки закона: какая редакция, какие изменения и исправления в ней учтены.</summary>
    public static string ConsolidatedNote(string? date, IReadOnlyList<EurLexModifier> modifiers, IReadOnlyList<string> extraCorrigenda)
    {
        var amendments = modifiers.Where(m => !m.IsCorrigendum).Select(m => m.Name).ToList();
        var corrections = modifiers.Count(m => m.IsCorrigendum);
        var parts = new List<string> { $"Konsolidierte Fassung{(date is null ? "" : " vom " + date)} (Amt für Veröffentlichungen der EU, Quelle: EUR-Lex)" };
        if (amendments.Count > 0) parts.Add("geändert durch " + string.Join(", ", amendments));
        if (corrections > 0) parts.Add(corrections == 1 ? "mit 1 Berichtigung" : $"mit {corrections} Berichtigungen");
        if (extraCorrigenda.Count > 0)
            parts.Add("zusätzlich eingearbeitet: " + string.Join(", ", extraCorrigenda.Select(c => $"Berichtigung {c}")));
        return string.Join("; ", parts) + ". Rechtsverbindlich ist nur das Amtsblatt der EU.";
    }
}

/// <summary>Номера CELEX актов ЕС (D45b).</summary>
public static class EurLexCelex
{
    /// <summary>«32026R0463» → «VO (EU) 2026/463», «32024L1346» → «RL (EU) 2024/1346»; иначе null.</summary>
    public static string? Abbreviation(string celex)
    {
        var m = System.Text.RegularExpressions.Regex.Match(celex, @"^3(\d{4})([RL])0*(\d+)$");
        if (!m.Success) return null;
        return $"{(m.Groups[2].Value == "R" ? "VO" : "RL")} (EU) {m.Groups[1].Value}/{m.Groups[3].Value}";
    }

    /// <summary>Сводная редакция «02024R1348-20260227» → акт «32024R1348»; иначе — сам номер.</summary>
    public static string BaseOf(string celex) =>
        celex.StartsWith('0') && celex.Length > 10 ? "3" + celex[1..10] : celex;
}
