namespace GesetzPortal.Core.Consultation;

/// <summary>
/// Счётчик отказов консультации по законам (решение владельца Q19, 02.11.2026): консультация отказала (нет основания
/// в нормах ядра), а поиск по всем законам предложил нормы этого закона. Только сокращение закона и дата —
/// без текста вопроса и без каких-либо данных о человеке. Показывает, какие законы добавлять в ядро следующими.
/// </summary>
public sealed class RefusalLawCount
{
    public long Id { get; set; }

    /// <summary>День по Берлину.</summary>
    public DateOnly Date { get; set; }

    /// <summary>Сокращение закона для показа: "MiLoG", "BEEG".</summary>
    public required string LawAbbreviation { get; set; }

    /// <summary>Сколько раз за день нормы этого закона предлагались после отказа.</summary>
    public int Count { get; set; }
}
