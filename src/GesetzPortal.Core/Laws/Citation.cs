namespace GesetzPortal.Core.Laws;

/// <summary>
/// Юридическая ссылка в немецком формате: "§ 535 Abs. 1 BGB", "Art. 1 Abs. 1 GG".
/// Одна точка формирования ссылок для всего сайта: в ответах, при чтении, в обучении.
/// </summary>
public readonly record struct Citation(string LawAbbreviation, string NormDesignation, string? SubsectionNumber = null)
{
    public static Citation For(Law law, Norm norm, string? subsectionNumber = null) =>
        new(law.DisplayAbbreviation, norm.Designation, subsectionNumber);

    public override string ToString() =>
        SubsectionNumber is { } n
            ? $"{NormDesignation} Abs. {n} {LawAbbreviation}"
            : $"{NormDesignation} {LawAbbreviation}";

    /// <summary>Относительный адрес на сайте без языкового префикса: "gesetze/bgb/535#abs-1".</summary>
    public static string PathFor(Law law, Norm norm, string? subsectionNumber = null) =>
        PathFor(law.Slug, norm.Number ?? norm.SourceId, subsectionNumber);

    /// <param name="normSegment">Номер нормы ("535a") или, если номера нет или он не уникален, doknr.</param>
    public static string PathFor(string lawSlug, string? normSegment = null, string? subsectionNumber = null)
    {
        var path = normSegment is null
            ? $"gesetze/{Uri.EscapeDataString(lawSlug)}"
            : $"gesetze/{Uri.EscapeDataString(lawSlug)}/{Uri.EscapeDataString(normSegment)}";
        return subsectionNumber is { } n ? $"{path}#abs-{Uri.EscapeDataString(n)}" : path;
    }

    /// <summary>Адрес на сайте с языковым префиксом: "/ru/gesetze/bgb/535#abs-1".</summary>
    public static string UrlFor(string languageCode, string lawSlug, string? normSegment = null, string? subsectionNumber = null) =>
        $"/{languageCode}/{PathFor(lawSlug, normSegment, subsectionNumber)}";
}
