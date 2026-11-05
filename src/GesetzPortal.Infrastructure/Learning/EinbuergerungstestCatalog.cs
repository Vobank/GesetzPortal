using System.Text.Json;
using System.Text.Json.Serialization;
using GesetzPortal.Core.Learning;

namespace GesetzPortal.Infrastructure.Learning;

/// <summary>
/// Откуда и когда собран каталог: адрес и дата PDF BAMF, его SHA-256 и отпечатки вопросов BAMF (для ежемесячной проверки,
/// сами тексты BAMF не хранятся — E12), Anlage 1.
/// </summary>
public sealed record EinbuergerungstestMeta(
    string BamfUrl,
    string BamfStand,
    string BamfSha256,
    string Anlage,
    IReadOnlyList<string> Renumbered,
    IReadOnlyList<OwnerCheck>? OwnerChecked = null,
    IReadOnlyDictionary<string, string>? BamfFingerprints = null);

/// <summary>Ответы, которые владелец сверил с официальным онлайн-тестом BAMF (oet.bamf.de): дата и вопросы.</summary>
public sealed record OwnerCheck(string Date, string Source, IReadOnlyList<string> Ids);

public sealed record EinbuergerungstestCatalogData(EinbuergerungstestMeta Meta, IReadOnlyList<TestQuestion> Questions)
{
    private Dictionary<string, TestQuestion>? _byId;

    public IReadOnlyDictionary<string, TestQuestion> ById => _byId ??= Questions.ToDictionary(q => q.Id);

    /// <summary>Вопросы темы по порядку каталога; для «land» — вопросы выбранной земли (код «BY»), без земли — пусто.</summary>
    public IReadOnlyList<TestQuestion> InTopic(string topic, string? stateCode = null)
    {
        if (topic != TestTopics.State) return [.. Questions.Where(q => q.Topic == topic)];
        var state = EinbuergerungstestCatalog.States.FirstOrDefault(s => s.Code == stateCode).Name;
        return state is null ? [] : [.. Questions.Where(q => q.State == state)];
    }
}

/// <summary>
/// Каталог вопросов теста «Leben in Deutschland» / Einbürgerungstest (E2): файл <c>Learning/einbuergerungstest.json</c>,
/// встроен в сборку. Собирается разовым инструментом <c>tools/einbtest/build-catalog.py</c> из Anlage 1 EinbTestV (база) и
/// PDF BAMF; файл — источник истины (ответы, темы и объяснения дописываются в него и проверяются тестами).
/// </summary>
public static class EinbuergerungstestCatalog
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private static readonly Lazy<EinbuergerungstestCatalogData> Embedded = new(() =>
    {
        var assembly = typeof(EinbuergerungstestCatalog).Assembly;
        var name = assembly.GetManifestResourceNames().Single(n => n.EndsWith("einbuergerungstest.json", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(name)!;
        return Parse(stream);
    });

    private static readonly Lazy<EinbuergerungstestCatalogData> EmbeddedBamf = new(() =>
        new EinbuergerungstestCatalogData(Embedded.Value.Meta, [.. Embedded.Value.Questions.Select(q => q.For(TestCatalogSource.Bamf))]));

    /// <summary>Каталог в варианте 1 (Anlage 1 EinbTestV, D43) — основной.</summary>
    public static EinbuergerungstestCatalogData Load() => Embedded.Value;

    /// <summary>Каталог в выбранном варианте источника (настройка <c>Learning:CatalogSource</c>, D43).</summary>
    public static EinbuergerungstestCatalogData Load(TestCatalogSource source) =>
        source == TestCatalogSource.Bamf ? EmbeddedBamf.Value : Embedded.Value;

    public static EinbuergerungstestCatalogData Parse(Stream json) =>
        JsonSerializer.Deserialize<EinbuergerungstestCatalogData>(json, Json)
        ?? throw new InvalidDataException("Каталог Einbürgerungstest пуст.");

    /// <summary>Коды земель в адресах вопросов («BY-01») — порядок как в каталоге.</summary>
    public static readonly IReadOnlyList<(string Code, string Name)> States =
    [
        ("BW", "Baden-Württemberg"), ("BY", "Bayern"), ("BE", "Berlin"), ("BB", "Brandenburg"), ("HB", "Bremen"),
        ("HH", "Hamburg"), ("HE", "Hessen"), ("MV", "Mecklenburg-Vorpommern"), ("NI", "Niedersachsen"),
        ("NW", "Nordrhein-Westfalen"), ("RP", "Rheinland-Pfalz"), ("SL", "Saarland"), ("SN", "Sachsen"),
        ("ST", "Sachsen-Anhalt"), ("SH", "Schleswig-Holstein"), ("TH", "Thüringen"),
    ];

    public static string IdFor(string? state, int number) =>
        state is null ? $"I-{number:000}" : $"{States.Single(s => s.Name == state).Code}-{number:00}";
}
