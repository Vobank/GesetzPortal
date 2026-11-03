namespace GesetzPortal.Importer;

public enum ImportMode
{
    /// <summary>Только ядро для консультаций (22 закона, несколько минут). Для разработки.</summary>
    Core,
    /// <summary>Все законы с gesetze-im-internet.de (~6500, несколько часов при первом запуске).</summary>
    All,
    /// <summary>Только законы из <see cref="ImportOptions.Laws"/>.</summary>
    List,
}

/// <summary>Настройки из секции "Import" в appsettings.json.</summary>
public sealed class ImportOptions
{
    public const string Section = "Import";

    public ImportMode Mode { get; set; } = ImportMode.Core;

    /// <summary>Адреса законов (slug) для режима List; в режиме Core добавляются к ядру.</summary>
    public string[] Laws { get; set; } = [];

    /// <summary>Запустить импорт сразу при старте.</summary>
    public bool RunOnStartup { get; set; } = true;

    /// <summary>Завершить программу после одного прогона (удобно для ручного запуска).</summary>
    public bool ExitAfterRun { get; set; }

    /// <summary>
    /// Разобрать законы заново, даже если файлы не изменились. Включается разово после
    /// улучшения парсера: dotnet run --project src\GesetzPortal.Importer -- --Import:ForceReparse=true
    /// </summary>
    public bool ForceReparse { get; set; }

    /// <summary>
    /// Только перенести словарь синонимов (Glossary/synonyms.json), глоссарий и отрасли законов (Areas/law-areas.json)
    /// в базу, законы не загружать:
    /// dotnet run --project src\GesetzPortal.Importer -- --Import:GlossaryOnly=true
    /// </summary>
    public bool GlossaryOnly { get; set; }

    /// <summary>
    /// Только перевести заголовки, которых ещё нет (Q22; настройки — секция "TitleTranslation"), законы не загружать:
    /// dotnet run --project src\GesetzPortal.Importer -- --Import:TranslateOnly=true --Import:ExitAfterRun=true
    /// </summary>
    public bool TranslateOnly { get; set; }

    /// <summary>
    /// Только «паспорта» норм на языке перевода для поиска (S14a): из переводов заголовков, векторы — локально (Ollama).
    /// Бесплатно. dotnet run --project src\GesetzPortal.Importer -- --Import:TitleIndexOnly=true --Import:ExitAfterRun=true
    /// </summary>
    public bool TitleIndexOnly { get; set; }

    /// <summary>
    /// Только распознать нераспознанные ссылки между нормами (после изменения правил, D34), законы не загружать:
    /// dotnet run --project src\GesetzPortal.Importer -- --Import:ResolveOnly=true --Import:ExitAfterRun=true
    /// </summary>
    public bool ResolveOnly { get; set; }

    /// <summary>Время ежедневного обновления по Берлину.</summary>
    public TimeSpan DailyAt { get; set; } = new(4, 0, 0);

    /// <summary>Пауза между законами, чтобы не перегружать сайт-источник.</summary>
    public int DelayBetweenLawsMs { get; set; } = 300;
}
