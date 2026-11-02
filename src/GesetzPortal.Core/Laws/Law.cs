namespace GesetzPortal.Core.Laws;

/// <summary>
/// Закон или другой нормативный акт (Gesetz, Verordnung …),
/// как он опубликован на gesetze-im-internet.de.
/// </summary>
public sealed class Law
{
    public int Id { get; set; }

    /// <summary>
    /// Короткий адрес закона на сайте — из сокращения, как пишут юристы: "bgb", "aufenthg", "asylg",
    /// "sgb-xii" (<see cref="LawNames.UrlSlug"/>). Если такой адрес уже занят другим законом —
    /// папка на gesetze-im-internet.de.
    /// </summary>
    public required string Slug { get; set; }

    /// <summary>
    /// Папка закона на gesetze-im-internet.de: "aufenthg_2004", "asylvfg_1992", "sgb_12".
    /// По ней закон скачивается и находится при импорте; на сайте не показывается.
    /// </summary>
    public required string SourceSlug { get; set; }

    /// <summary>Юридическое сокращение (jurabk): "BGB", "StGB", "AufenthG".</summary>
    public required string Abbreviation { get; set; }

    /// <summary>Официальное сокращение (amtabk), если отличается от юридического.</summary>
    public string? OfficialAbbreviation { get; set; }

    /// <summary>
    /// Сокращение для показа и цитирования: официальное, если есть ("AufenthG", "AsylG", "StAG"),
    /// иначе юридическое (у них бывает год: "AufenthG 2004", "AsylVfG 1992");
    /// книги SGB — римскими цифрами ("SGB XII").
    /// </summary>
    public string DisplayAbbreviation => LawNames.DisplayAbbreviation(OfficialAbbreviation, Abbreviation);

    /// <summary>Название для показа: без хвоста "(Artikel 1 des Gesetzes vom …)" (см. <see cref="LawNames"/>).</summary>
    public string DisplayTitle => LawNames.DisplayTitle(Title);

    /// <summary>Полное название (langue): "Bürgerliches Gesetzbuch".</summary>
    public required string Title { get; set; }

    /// <summary>Краткое название (kurzue), если есть.</summary>
    public string? ShortTitle { get; set; }

    public LawKind Kind { get; set; } = LawKind.Law;

    public LegalArea Area { get; set; } = LegalArea.Unclassified;

    /// <summary>Откуда отрасль (Q18): справочник, правило, модель (не проверено) или проверено человеком.</summary>
    public LegalAreaSource AreaSource { get; set; } = LegalAreaSource.None;

    /// <summary>Дата подписания (Ausfertigungsdatum).</summary>
    public DateOnly? EnactedOn { get; set; }

    /// <summary>Место публикации: "BGBl. I S. 42, 2909".</summary>
    public string? PublicationReference { get; set; }

    /// <summary>Отметка о последних изменениях (Stand) в исходном виде.</summary>
    public string? StatusNote { get; set; }

    /// <summary>
    /// Входит ли закон в проверенное ядро для консультаций.
    /// Читать и искать можно все законы, а консультация сначала включается только для ядра.
    /// </summary>
    public bool IsConsultationEnabled { get; set; }

    /// <summary>
    /// Сколько других законов ссылаются на нормы этого закона (действующие редакции, распознанные ссылки) —
    /// «вес» закона для поиска на сайте (решение S11): BGB ~430, узкие законы — единицы.
    /// Пересчитывается после каждого импорта (<c>LawImportance</c>).
    /// </summary>
    public int CitingLawCount { get; set; }

    /// <summary>SHA-256 скачанного XML: если не изменился, импорт закон пропускает.</summary>
    public string? SourceHash { get; set; }

    /// <summary>Когда закон последний раз разбирался импортом (файл изменился или повторный разбор).</summary>
    public DateTimeOffset? LastImportedAt { get; set; }

    /// <summary>
    /// Когда импорт последний раз сверял закон с gesetze-im-internet.de — даже если ничего не изменилось.
    /// На сайте: «по состоянию на». Это не дата вступления изменений в силу (см. known-issues).
    /// </summary>
    public DateTimeOffset? LastCheckedAt { get; set; }

    public List<StructureNode> StructureNodes { get; } = [];

    public List<Norm> Norms { get; } = [];
}

public enum LawKind
{
    /// <summary>Gesetz</summary>
    Law,
    /// <summary>Verordnung</summary>
    Ordinance,
    /// <summary>Bekanntmachung, Abkommen и прочее</summary>
    Other
}

/// <summary>
/// Отрасль права (решение Q18: 17 отраслей, близко к делению FNA). Используется для навигации, фильтров и режима обучения.
/// Значения хранятся строками — новые добавляются в конец.
/// </summary>
public enum LegalArea
{
    Unclassified,
    /// <summary>Verfassungsrecht</summary>
    Constitutional,
    /// <summary>Zivilrecht (включая семейное и наследственное)</summary>
    Civil,
    /// <summary>Handels- und Gesellschaftsrecht</summary>
    Commercial,
    /// <summary>Arbeitsrecht</summary>
    Labour,
    /// <summary>Strafrecht</summary>
    Criminal,
    /// <summary>Verwaltungsrecht</summary>
    Administrative,
    /// <summary>Aufenthalts- und Migrationsrecht</summary>
    Migration,
    /// <summary>Sozialrecht</summary>
    Social,
    /// <summary>Steuerrecht</summary>
    Tax,
    /// <summary>Prozessrecht (ZPO, StPO, VwGO …)</summary>
    Procedure,
    /// <summary>Banken, Kapitalmarkt, Versicherung, Geld (KWG, WpHG, VVG, MünzG)</summary>
    Finance,
    /// <summary>Wirtschaft, Gewerbe, Energie, Telekommunikation (GewO, GWB, EnWG, HwO)</summary>
    Economy,
    /// <summary>Verkehr (StVG, StVO, LuftVG, Eisenbahn, Schifffahrt)</summary>
    Transport,
    /// <summary>Umwelt, Landwirtschaft, Tierschutz (BImSchG, KrWG, TierSchG)</summary>
    Environment,
    /// <summary>Gesundheit, Arzneimittel, Lebensmittel (IfSG, AMG, LFGB)</summary>
    Health,
    /// <summary>Bildung, Wissenschaft, Kultur, Medien (BBiG, BAföG, UrhG)</summary>
    Education,
    /// <summary>Verteidigung und Bundeswehr (SG, WPflG)</summary>
    Defence
}

/// <summary>Откуда у закона отрасль (Q18).</summary>
public enum LegalAreaSource
{
    /// <summary>Не определена.</summary>
    None,
    /// <summary>Справочник <c>LawCatalog</c> — разметка вручную.</summary>
    Catalog,
    /// <summary>Постановление — отрасль закона, на основании которого издано (Eingangsformel).</summary>
    ParentLaw,
    /// <summary>Явный признак в названии («Sozialgesetzbuch», «Ausbildungsverordnung» …).</summary>
    TitleRule,
    /// <summary>Локальная модель (gemma), не проверено.</summary>
    Model,
    /// <summary>Проверено человеком.</summary>
    Reviewed
}
