namespace GesetzPortal.Core.Laws;

/// <summary>
/// Юридическая ссылка в немецком формате: "§ 535 Abs. 1 BGB", "Art. 1 Abs. 1 GG".
/// Одна точка формирования ссылок для всего сайта: в ответах, при чтении, в обучении.
/// </summary>
public readonly record struct Citation(string LawAbbreviation, string NormDesignation, string? SubsectionNumber = null)
{
    public static Citation For(Law law, Norm norm, string? subsectionNumber = null) =>
        new(law.Abbreviation, norm.Designation, subsectionNumber);

    public override string ToString() =>
        SubsectionNumber is { } n
            ? $"{NormDesignation} Abs. {n} {LawAbbreviation}"
            : $"{NormDesignation} {LawAbbreviation}";

    /// <summary>Относительный адрес на сайте без языкового префикса: "gesetze/bgb/535#abs-1".</summary>
    public static string PathFor(Law law, Norm norm, string? subsectionNumber = null)
    {
        var path = $"gesetze/{law.Slug}/{norm.Number ?? norm.SourceId}";
        return subsectionNumber is { } n ? $"{path}#abs-{n}" : path;
    }
}
