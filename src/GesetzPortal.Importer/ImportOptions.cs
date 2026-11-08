using GesetzPortal.Infrastructure.Import;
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
    /// Резервная копия переводов заголовков (D41): выгрузить все переводы из базы в файл (сжатый JSON Lines) и выйти:
    /// dotnet run --project src\GesetzPortal.Importer -- --Import:ExportTranslations=data\title-translations.jsonl.gz --Import:ExitAfterRun=true
    /// </summary>
    public string? ExportTranslations { get; set; }

    /// <summary>
    /// Восстановить переводы заголовков из резервной копии (D41): добавляются только недостающие записи, существующие не
    /// меняются и не удаляются; API не вызывается (бесплатно):
    /// dotnet run --project src\GesetzPortal.Importer -- --Import:RestoreTranslations=data\title-translations.jsonl.gz --Import:ExitAfterRun=true
    /// </summary>
    public string? RestoreTranslations { get; set; }

    /// <summary>
    /// Заменить ВСЕ переводы заголовков в базе переводами из файла резервной копии — одной транзакцией: при любой ошибке в
    /// базе остаются прежние (обновление сервера, 06.11.2026). Перед этим — резервная копия базы.
    /// dotnet run --project src\GesetzPortal.Importer -- --Import:ReplaceTranslations=data/title-translations.jsonl.gz --Import:ExitAfterRun=true
    /// </summary>
    public string? ReplaceTranslations { get; set; }

    /// <summary>
    /// Акты ЕС с EUR-Lex (номера CELEX через запятую), проба импорта D45 — только чтение, источник указывается на сайте:
    /// dotnet run --project src\GesetzPortal.Importer -- --Import:EurLex=32024R1347,32024R1348,32024R1351 --Import:ExitAfterRun=true
    /// Адрес закона в базе — «eurlex-32024r1348» (SourceSlug); после импорта — распознавание ссылок из немецких законов.
    /// </summary>
    public string? EurLex { get; set; }

    /// <summary>Куда записать отчёт о загрузке актов ЕС (какая редакция, какие исправления применены) — Markdown (D45b).</summary>
    public string? EurLexReport { get; set; }

    /// <summary>
    /// Только «паспорта» норм на языке перевода для поиска (S14a): из переводов заголовков, векторы — локально (Ollama).
    /// Бесплатно. dotnet run --project src\GesetzPortal.Importer -- --Import:TitleIndexOnly=true --Import:ExitAfterRun=true
    /// </summary>
    public bool TitleIndexOnly { get; set; }

    /// <summary>
    /// Только сверка сумм и ставок в текстах с законами (D69, реестр Editorial/figures.json): что надо проверить — в журнал.
    /// dotnet run --project src\GesetzPortal.Importer -- --Import:FiguresOnly=true --Import:ExitAfterRun=true
    /// </summary>
    public bool FiguresOnly { get; set; }

    /// <summary>
    /// Только распознать нераспознанные ссылки между нормами (после изменения правил, D34), законы не загружать:
    /// dotnet run --project src\GesetzPortal.Importer -- --Import:ResolveOnly=true --Import:ExitAfterRun=true
    /// </summary>
    public bool ResolveOnly { get; set; }

    /// <summary>Время обновления по Берлину (и для ежедневного, и для еженедельного).</summary>
    public TimeSpan DailyAt { get; set; } = new(4, 0, 0);

    /// <summary>
    /// Как часто обновлять законы (решение владельца 04.11.2026, D36): на этом компьютере — раз в неделю
    /// (<see cref="WeeklyOn"/> в <see cref="DailyAt"/>), на сервере можно вернуть <see cref="ImportSchedule.Daily"/>.
    /// Если программа запустилась, а с прошлого обновления прошло больше интервала (компьютер был выключен), обновление
    /// начинается сразу.
    /// </summary>
    public ImportSchedule Schedule { get; set; } = ImportSchedule.Daily;

    /// <summary>День недели для еженедельного обновления.</summary>
    public DayOfWeek WeeklyOn { get; set; } = DayOfWeek.Monday;

    /// <summary>Пауза между законами, чтобы не перегружать сайт-источник.</summary>
    public int DelayBetweenLawsMs { get; set; } = 300;
}
