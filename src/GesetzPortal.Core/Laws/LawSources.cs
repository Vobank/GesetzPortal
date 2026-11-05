namespace GesetzPortal.Core.Laws;

/// <summary>
/// Источник текста закона (D45): немецкие законы — gesetze-im-internet.de (<see cref="Law.SourceSlug"/> — папка там,
/// «aufenthg_2004»); акты ЕС — EUR-Lex (<see cref="Law.SourceSlug"/> — «eurlex-» и номер CELEX: «eurlex-32024r1348»).
/// </summary>
public static class LawSources
{
    public const string EurLexPrefix = "eurlex-";

    public static string EurLexSourceSlug(string celex) => EurLexPrefix + celex.Trim().ToLowerInvariant();

    public static bool IsEurLex(string sourceSlug) => sourceSlug.StartsWith(EurLexPrefix, StringComparison.Ordinal);

    /// <summary>Номер CELEX из адреса источника: «eurlex-32024r1348» → «32024R1348»; null — не акт ЕС.</summary>
    public static string? Celex(string sourceSlug) =>
        IsEurLex(sourceSlug) ? sourceSlug[EurLexPrefix.Length..].ToUpperInvariant() : null;

    /// <summary>Адрес акта на EUR-Lex для читателя.</summary>
    public static string? EurLexUrl(string sourceSlug) =>
        Celex(sourceSlug) is { } celex ? $"https://eur-lex.europa.eu/legal-content/DE/TXT/?uri=CELEX:{celex}" : null;
}
