namespace GesetzPortal.Core.Consultation;

/// <summary>
/// Нормы вне ядра консультации, которые принёс второй заход (C15; решение владельца 08.11.2026: «нормы — из всех законов…
/// Записывай, из каких законов вне ядра приходят нормы, — покажем юристу»). Только закон, норма и день — без текста
/// вопроса и без данных о человеке. Отчёт: `dotnet run --project tools\GesetzPortal.Eval -- outside-core <файл.md>`.
/// </summary>
public sealed class OutsideCoreNormCount
{
    public long Id { get; set; }

    /// <summary>День по Берлину.</summary>
    public DateOnly Date { get; set; }

    /// <summary>Сокращение закона: "BABRiGeschwV 1978", "BEEG".</summary>
    public required string LawAbbreviation { get; set; }

    /// <summary>Норма: "§ 1".</summary>
    public required string Norm { get; set; }

    /// <summary>Сколько раз за день эта норма добавлялась вторым заходом.</summary>
    public int Count { get; set; }
}
