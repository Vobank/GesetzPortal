namespace GesetzPortal.Infrastructure.Reading;

/// <summary>Связанная норма: куда ведёт строка, её текст (строка интерфейса) и подпись ссылки — немецкое обозначение нормы.</summary>
public sealed record RelatedNorm(string LawSlug, string Segment, string TextKey, string Label);

/// <summary>
/// Нейтральные перекрёстные строки между нормами (решение владельца 05.11.2026, D45d): один текст и ссылка, без пояснений и
/// оценок. Сейчас — два списка безопасных стран происхождения: по праву ЕС (Anhang II VO (EU) 2024/1348) и по немецкому праву
/// (Anlage II zu § 29a AsylG). Строка показывается, только если вторая норма есть в базе (<see cref="LawReader.NormExistsAsync"/>).
/// </summary>
public static class RelatedNorms
{
    private static readonly Dictionary<(string Law, string Segment), RelatedNorm> Map = new()
    {
        [("vo-eu-2024-1348", "anhang-ii")] = new("asylg", "anlage-ii", "SafeCountriesOtherDe", "Anlage II zu § 29a AsylG"),
        [("asylg", "anlage-ii")] = new("vo-eu-2024-1348", "anhang-ii", "SafeCountriesOtherEu", "Anhang II der Verordnung (EU) 2024/1348"),
    };

    public static RelatedNorm? For(string lawSlug, string segment) => Map.GetValueOrDefault((lawSlug, segment));

    public static IEnumerable<(string Law, string Segment, RelatedNorm Related)> All =>
        Map.Select(p => (p.Key.Law, p.Key.Segment, p.Value));
}
