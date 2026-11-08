using System.Globalization;
using System.Text.Json;

namespace GesetzPortal.Infrastructure.Packages;

/// <summary>Пакет из packages.json.</summary>
public sealed record PackageDefinition(string Code, int Credits, int PriceCents);

/// <summary>
/// Предложение пакетов — файл Packages/packages.json в сборке (шаг h, 07.11.2026). Цены, НДС, надпись кнопки заказа,
/// тексты о праве отзыва и все тексты страниц пакетов — только там (решение владельца: «держи в одном месте, чтобы после
/// юриста легко поменять»). Черновик, не проверено юристом.
/// </summary>
public sealed class PackageOffer
{
    public required string TermsVersion { get; init; }
    public required string Currency { get; init; }
    public int VatPercent { get; init; }
    public int FreeCreditsOnSignup { get; init; }

    /// <summary>Общий потолок бесплатных ответов за календарный месяц по Берлину (Q4, вариант 3); 0 — без потолка.</summary>
    public int FreeCreditsMonthlyCap { get; init; }

    /// <summary>«Дело» хранится столько месяцев после последнего вопроса (Q28; решение владельца 08.11.2026 — 3).</summary>
    public int CaseRetentionMonths { get; init; } = 3;

    /// <summary>Бесплатных уточнений в деле (решение владельца 08.11.2026 — первое бесплатно).</summary>
    public int FreeFollowUps { get; init; } = 1;
    public bool ChargeRefusals { get; init; }
    public int WithdrawalDays { get; init; } = 14;
    public int LoginLinkMinutes { get; init; } = 30;
    public required IReadOnlyList<PackageDefinition> Packages { get; init; }

    /// <summary>Тексты по языкам: "de", "ru".</summary>
    public required IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Texts { get; init; }

    public PackageDefinition? Find(string? code) => Packages.FirstOrDefault(p => p.Code == code);

    /// <summary>Текст на языке страницы; нет такого языка — немецкий (как юридические страницы).</summary>
    public string Text(string lang, string key, params object[] args)
    {
        var texts = Texts.TryGetValue(lang, out var own) && own.ContainsKey(key) ? own : Texts["de"];
        var text = texts.TryGetValue(key, out var value) ? value : throw new KeyNotFoundException($"packages.json: нет текста «{key}».");
        return args.Length == 0 ? text : string.Format(CultureFor(lang), text, args);
    }

    /// <summary>Язык, на котором реально показан текст (для атрибута lang).</summary>
    public string TextLanguage(string lang) => Texts.ContainsKey(lang) ? lang : "de";

    /// <summary>
    /// Язык конкретного текста: юридические тексты (право отзыва, согласие) на 10 языках не переводятся до проверки
    /// владельцем и юристом (задание 08.11.2026) — показываются по-немецки, с lang="de".
    /// </summary>
    public string TextLanguage(string lang, string key) =>
        Texts.TryGetValue(lang, out var own) && own.ContainsKey(key) ? lang : "de";

    /// <summary>Сумма для людей: «4,99 €».</summary>
    public string Money(int cents, string lang) =>
        (cents / 100m).ToString("C", MoneyCulture(lang));

    /// <summary>НДС, входящий в цену с НДС (округление до цента).</summary>
    public static int VatPart(int grossCents, int vatPercent) =>
        vatPercent <= 0 ? 0 : (int)Math.Round(grossCents * vatPercent / (100m + vatPercent), MidpointRounding.AwayFromZero);

    private static CultureInfo CultureFor(string lang)
    {
        try { return CultureInfo.GetCultureInfo(lang); }
        catch (CultureNotFoundException) { return CultureInfo.InvariantCulture; }
    }

    private CultureInfo MoneyCulture(string lang)
    {
        // Цена в евро — с немецкой записью суммы, но с разделителями языка страницы
        var culture = (CultureInfo)CultureFor(lang).Clone();
        culture.NumberFormat.CurrencySymbol = Currency == "EUR" ? "€" : Currency;
        culture.NumberFormat.CurrencyDecimalDigits = 2;
        if (culture.NumberFormat.CurrencyPositivePattern is 0 or 2) culture.NumberFormat.CurrencyPositivePattern = 3; // «4,99 €»
        return culture;
    }

    public static PackageOffer Load()
    {
        using var stream = typeof(PackageOffer).Assembly.GetManifestResourceStream("GesetzPortal.Infrastructure.Packages.packages.json")
            ?? throw new InvalidOperationException("Нет Packages/packages.json в сборке Infrastructure.");
        return Parse(stream);
    }

    public static PackageOffer Parse(Stream stream)
    {
        var file = JsonSerializer.Deserialize<OfferFile>(stream, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        }) ?? throw new InvalidOperationException("Пустой packages.json.");
        return new PackageOffer
        {
            TermsVersion = file.TermsVersion,
            Currency = file.Currency,
            VatPercent = file.VatPercent,
            FreeCreditsOnSignup = file.FreeCreditsOnSignup,
            FreeCreditsMonthlyCap = file.FreeCreditsMonthlyCap,
            CaseRetentionMonths = file.CaseRetentionMonths,
            FreeFollowUps = file.FreeFollowUps,
            ChargeRefusals = file.ChargeRefusals,
            WithdrawalDays = file.WithdrawalDays,
            LoginLinkMinutes = file.LoginLinkMinutes,
            Packages = file.Packages,
            Texts = file.Texts.ToDictionary(t => t.Key, t => (IReadOnlyDictionary<string, string>)t.Value),
        };
    }

    private sealed record OfferFile(string TermsVersion, string Currency, int VatPercent, int FreeCreditsOnSignup, bool ChargeRefusals,
        int WithdrawalDays, int LoginLinkMinutes, List<PackageDefinition> Packages, Dictionary<string, Dictionary<string, string>> Texts,
        int FreeCreditsMonthlyCap = 0, int CaseRetentionMonths = 3, int FreeFollowUps = 1);
}
