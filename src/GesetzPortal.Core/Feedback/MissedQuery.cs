namespace GesetzPortal.Core.Feedback;

/// <summary>
/// Вопрос, по которому поиск не помог (Q26, «да» владельца 08.11.2026): человек отправил его сам, только по желанию и с
/// галочкой согласия. Хранится текст, язык, дата, «ничего не нашлось» или «не подошло» и нормы, которые показал поиск, —
/// без IP, имени, e-mail и cookies. Удаляется через полгода (импортёр) или по коду удаления.
/// </summary>
public sealed class MissedQuery
{
    public long Id { get; set; }

    /// <summary>Текст вопроса (до 1 000 знаков; человек мог исправить или сократить).</summary>
    public required string Text { get; set; }

    /// <summary>Язык интерфейса: "ru".</summary>
    public required string LanguageCode { get; set; }

    /// <summary>Что было: <see cref="MissedQueryKind"/>.</summary>
    public MissedQueryKind Kind { get; set; }

    /// <summary>Нормы, которые показал поиск, через «; » («§ 573 BGB; § 574 BGB»), до 10; пусто — ничего не показал.</summary>
    public string? ShownNorms { get; set; }

    /// <summary>Код удаления, который человек видит после отправки (8 знаков без похожих букв: «K7Q2XPMA»).</summary>
    public required string DeleteCode { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

public enum MissedQueryKind
{
    /// <summary>Подходящих норм не нашли (S13).</summary>
    NothingFound,

    /// <summary>Нормы были, но не подошли.</summary>
    NotFitting,
}
