using GesetzPortal.Core.Laws;

namespace GesetzPortal.Infrastructure.Gii;

// Результат разбора одного XML-файла с gesetze-im-internet.de (GII).
// Это промежуточные данные: импортёр сравнивает их с базой и сохраняет только изменения.

public sealed record GiiLaw(
    string Abbreviation,
    string? OfficialAbbreviation,
    string Title,
    string? ShortTitle,
    DateOnly? EnactedOn,
    string? PublicationReference,
    string? StatusNote,
    IReadOnlyList<GiiStructureNode> StructureNodes,
    IReadOnlyList<GiiNorm> Norms);

/// <param name="Code">gliederungskennzahl: по 3 цифры на уровень ("010", "010020").</param>
public sealed record GiiStructureNode(string Code, string Designation, string? Title, int Order)
{
    /// <summary>Код родителя: "010020" → "010". null для верхнего уровня.</summary>
    public string? ParentCode => Code.Length > 3 ? Code[..^3] : null;
}

public sealed record GiiNorm(
    string SourceId,
    NormKind Kind,
    string Designation,
    string? Number,
    string? Title,
    int Order,
    string? StructureCode,
    bool IsRepealed,
    IReadOnlyList<GiiSubsection> Subsections);

public sealed record GiiSubsection(string? Number, string Text, string Html, IReadOnlyList<GiiReference> References);

/// <param name="Kind">Section для "§", Article для "Art."/"Artikel".</param>
/// <param name="LawAbbreviation">Сокращение закона ("BGB", "SGB 2"); null — не указано.</param>
/// <param name="LawName">Полное название из текста ("Strafgesetzbuches"); null — не указано.</param>
/// <param name="IsExternal">Акт ЕС или другой внешний акт — не связывается с нормами в базе.</param>
/// <param name="RangeStart">Ссылка — конец диапазона ("§§ 535 bis 548" → 548): номер начала ("535").</param>
public sealed record GiiReference(
    string RawText,
    NormKind Kind,
    string NormNumber,
    string? SubsectionNumber,
    string? LawAbbreviation = null,
    string? LawName = null,
    bool IsExternal = false,
    string? RangeStart = null)
{
    public bool IsInternal => LawAbbreviation is null && LawName is null && !IsExternal;
}
