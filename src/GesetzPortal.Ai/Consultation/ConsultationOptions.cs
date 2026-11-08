namespace GesetzPortal.Ai.Consultation;

/// <summary>
/// Настройки консультации, секция "Consultation". Модель меняется настройкой (решение C1):
/// <list type="bullet">
/// <item><c>Provider = "Ollama"</c> — открытая модель локально (бесплатно), <c>Model</c> — имя в Ollama;</item>
/// <item><c>Provider = "Anthropic"</c> — Claude через платный API. Ключ — только в переменной окружения
///   GESETZPORTAL_ANTHROPIC_API_KEY (D35), не в репозитории; включать только с согласия владельца.</item>
/// </list>
/// </summary>
public sealed class ConsultationOptions
{
    public const string Section = "Consultation";

    public string Provider { get; set; } = "Ollama";

    public string Model { get; set; } = "gemma4:12b";

    /// <summary>Адрес Ollama (для Provider = "Ollama").</summary>
    public string Endpoint { get; set; } = "http://127.0.0.1:11434";

    /// <summary>Сколько норм из поиска показывать модели.</summary>
    public int ContextNorms { get; set; } = 6;

    /// <summary>Переводы терминов из юридического глоссария в запросе к модели (D7, Q16).</summary>
    public bool UseGlossary { get; set; } = true;

    /// <summary>Сколько терминов глоссария передавать модели.</summary>
    public int MaxGlossaryTerms { get; set; } = 10;

    /// <summary>Сколько норм словаря синонимов показывать сверх найденных (S7).</summary>
    public int MaxDictionaryNorms { get; set; } = 3;

    /// <summary>
    /// Предел текста одной нормы: таблицы и приложения иначе займут весь контекст. 12 000 знаков — целиком
    /// 99 % норм (при 4000 в пробе обрезались нужные § 1 KSchG, § 10 StAG, § 29, § 30 AufenthG).
    /// </summary>
    public int MaxCharsPerNorm { get; set; } = 12000;

    /// <summary>
    /// Второй заход (C15): черновик называет недостающие нормы строкой «CHECK:», код достаёт их текст из базы, ответ
    /// пишется заново с ними. До замера и решения владельца — выключено.
    /// </summary>
    public bool VerifyNorms { get; set; }

    /// <summary>
    /// Платная модель (Anthropic) в режиме разработки — только если явно включено этим флагом (решение владельца 08.11.2026:
    /// «когда я сам пробую сайт у себя, консультация по умолчанию отвечает бесплатной gemma; Opus — только если я явно
    /// включу»). Без флага сайт в разработке с платной моделью не запускается.
    /// </summary>
    public bool PaidModelConfirmed { get; set; }

    /// <summary>Сколько норм из строки CHECK добавлять, не больше.</summary>
    public int MaxCheckNorms { get; set; } = 3;

    /// <summary>
    /// Предел текста всех норм вместе (~14 тыс. токенов немецкого текста). Если нормы длиннее, самые длинные
    /// укорачиваются поровну, короткие остаются целыми. Должен помещаться в <see cref="ContextTokens"/>
    /// вместе с инструкциями и ответом.
    /// </summary>
    public int MaxCharsTotal { get; set; } = 45000;

    /// <summary>Размер контекста модели в Ollama (num_ctx): инструкции + нормы + вопрос + ответ.</summary>
    public int ContextTokens { get; set; } = 24576;

    /// <summary>Ответ не на языке вопроса — один повторный запрос с напоминанием (решение C5).</summary>
    public bool RetryWrongLanguage { get; set; } = true;

    /// <summary>
    /// При отказе «в нормах ответа нет» — до <see cref="ConsultationService.MaxOutsideCoreHints"/> ссылок на нормы законов
    /// вне ядра, найденные поиском по всем законам (решение владельца Q19). Модели не передаются.
    /// </summary>
    public bool OutsideCoreHints { get; set; } = true;

    /// <summary>Считать отказы по законам подсказок (только сокращение закона и дата, Q19).</summary>
    public bool CountRefusals { get; set; } = true;

    /// <summary>Считать нормы вне ядра, которые принёс второй заход (C15; программа пробы — не считает).</summary>
    public bool CountOutsideCore { get; set; } = true;

    /// <summary>
    /// Предел токенов ответа. У рассуждающих моделей (gpt-oss) сюда входит и рассуждение, поэтому для них
    /// предел нужен больше (например, 8000), иначе ответ обрывается.
    /// </summary>
    public int MaxAnswerTokens { get; set; } = 2000;

    /// <summary>Для Ollama: рассуждение модели — "false" (по умолчанию), "true" или для gpt-oss "low"/"medium"/"high".</summary>
    public string Think { get; set; } = "false";

    /// <summary>Для Ollama: низкая — меньше «фантазии».</summary>
    public double Temperature { get; set; } = 0.2;

    /// <summary>Для Ollama: сколько держать модель в памяти после запроса ("30m"); null — как настроено в Ollama (5 минут).</summary>
    public string? KeepAlive { get; set; }

    /// <summary>Для Anthropic: глубина рассуждения (low, medium, high).</summary>
    public string Effort { get; set; } = "medium";

    /// <summary>
    /// Дневной предел расходов на консультацию, долл. США (по Берлину). Исчерпан —
    /// «Сервис сейчас недоступен» до полуночи. 0 — без предела. Жёсткий месячный предел — в Console (workspace сервера).
    /// </summary>
    public decimal DailyBudgetUsd { get; set; } = 2m;

    /// <summary>Цена за миллион токенов вместо таблицы <see cref="ModelPrices"/> (если цены изменятся).</summary>
    public decimal? InputPricePerMTok { get; set; }

    public decimal? OutputPricePerMTok { get; set; }
}
