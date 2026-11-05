using GesetzPortal.Core.Laws;

namespace GesetzPortal.Infrastructure.Reading;

// Данные для страниц чтения. Только то, что нужно показать: без сущностей EF и без языка сайта.
// Адрес нормы — "сегмент": номер ("535a") или doknr, если номера нет или он в законе не уникален.

public sealed record LawHeader(
    int Id,
    string Slug,
    string Abbreviation,
    string Title,
    string? ShortTitle,
    LegalArea Area,
    LegalAreaSource AreaSource,
    DateOnly? EnactedOn,
    string? PublicationReference,
    string? StatusNote,
    /// <summary>Когда импорт последний раз сверял закон с gesetze-im-internet.de.</summary>
    DateTimeOffset? CheckedAt,
    /// <summary>Источник (D45): папка на gesetze-im-internet.de или «eurlex-…» для актов ЕС.</summary>
    string SourceSlug = "")
{
    /// <summary>Адрес акта ЕС на EUR-Lex; null — немецкий закон.</summary>
    public string? EurLexUrl => LawSources.EurLexUrl(SourceSlug);
}

/// <summary>Строка оглавления: раздел (Buch, Abschnitt …) с вложенными строками или норма.</summary>
/// <param name="Segment">Адрес нормы; null — это раздел, а не норма.</param>
public sealed record OutlineItem(
    string Designation,
    string? Title,
    string? Segment,
    bool IsRepealed,
    IReadOnlyList<OutlineItem> Children)
{
    public bool IsNorm => Segment is not null;

    /// <summary>Сколько норм внутри (для разделов).</summary>
    public int NormCount => IsNorm ? 1 : Children.Sum(c => c.NormCount);
}

public sealed record LawOutline(LawHeader Law, IReadOnlyList<OutlineItem> Items, int NormCount);

public sealed record NormLink(string Designation, string? Title, string Segment);

/// <summary>Раздел оглавления над нормой: "Buch 2", "Recht der Schuldverhältnisse".</summary>
public sealed record Crumb(string Designation, string? Title);

/// <summary>Распознанная ссылка из абзаца: что в тексте и куда ведёт.</summary>
public sealed record OutgoingLink(string RawText, string NormNumber, string TargetLawSlug, string TargetSegment, string? TargetSubsection);

public sealed record SubsectionView(string? Number, string Html, string Text, IReadOnlyList<OutgoingLink> Links);

/// <summary>Норма, которая ссылается на открытую.</summary>
public sealed record IncomingReference(
    string LawSlug,
    string LawAbbreviation,
    string Designation,
    string? Title,
    string Segment,
    IReadOnlyList<string> SubsectionNumbers);

public sealed record NormPage(
    LawHeader Law,
    string Designation,
    string? Title,
    NormKind Kind,
    string Segment,
    bool IsRepealed,
    IReadOnlyList<Crumb> Breadcrumb,
    NormLink? Previous,
    NormLink? Next,
    IReadOnlyList<SubsectionView> Subsections,
    IReadOnlyList<IncomingReference> Incoming,
    int IncomingTotal)
{
    public Citation Citation => new(Law.Abbreviation, Designation);
}

/// <summary>Термин глоссария для страницы «Глоссарий» (G1, D12): немецкий термин, перевод на язык страницы, основная норма.</summary>
/// <param name="Translation">Перевод на язык страницы; null — на немецкой странице или перевода нет.</param>
public sealed record GlossaryEntry(string Term, string Slug, string? Definition, string? Translation, string? Explanation,
    bool TranslationReviewed, string? NormLawSlug, string? NormSegment, string? NormCitation);
