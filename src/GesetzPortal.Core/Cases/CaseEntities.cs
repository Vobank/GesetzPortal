namespace GesetzPortal.Core.Cases;

/// <summary>
/// «Дело» (решение владельца 08.11.2026, вариант А, Q28): вопрос человека и уточнения к нему — одна страница, ответ
/// оформлен как документ, уточнения — пронумерованными разделами ниже. Хранится 3 месяца после последнего вопроса
/// (packages.json: caseRetentionMonths), удаляется человеком в любой момент — сразу и без восстановления.
/// </summary>
public sealed class ConsultationCase
{
    public Guid Id { get; set; }

    /// <summary>Аккаунт (пакеты, D54).</summary>
    public Guid AccountId { get; set; }

    /// <summary>Номер дела у этого человека: «Дело № 3».</summary>
    public int Number { get; set; }

    /// <summary>Название — начало первого вопроса.</summary>
    public string Title { get; set; } = "";

    /// <summary>Язык страницы, на которой задан первый вопрос.</summary>
    public string Language { get; set; } = "de";

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Последний вопрос в деле — от него считается срок хранения.</summary>
    public DateTimeOffset LastActivityAt { get; set; }

    public List<CaseEntry> Entries { get; set; } = [];
}

/// <summary>Раздел дела: вопрос (1) или уточнение (2, 3 …) и ответ консультации.</summary>
public sealed class CaseEntry
{
    public long Id { get; set; }
    public Guid CaseId { get; set; }

    /// <summary>Номер раздела в деле: 1 — вопрос, дальше — уточнения.</summary>
    public int Position { get; set; }

    public string Question { get; set; } = "";

    /// <summary>Статус ответа консультации ("Answer", "NoBasis" …).</summary>
    public string Status { get; set; } = "";

    /// <summary>Текст ответа модели (после строки статуса), как его разбирает страница ответа.</summary>
    public string AnswerText { get; set; } = "";

    /// <summary>Показанные модели нормы с текстом (JSON) — для колонки «Нормы» и ссылок.</summary>
    public string NormsJson { get; set; } = "[]";

    /// <summary>Проверенные ссылки ответа (JSON) — ссылки строятся так же, как на странице ответа.</summary>
    public string CitationsJson { get; set; } = "[]";

    public string Model { get; set; } = "";

    /// <summary>Списан ли ответ из пакета (первое уточнение бесплатно).</summary>
    public bool Charged { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
