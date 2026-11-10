using System.Globalization;
using System.Resources;
using System.Text;
using System.Threading.Channels;
using GesetzPortal.Core.Localization;
using GesetzPortal.Infrastructure.Mail;
using GesetzPortal.Web.Components.Mail;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace GesetzPortal.Web.Mail;

/// <summary>Кнопка письма: текст и адрес.</summary>
public sealed record MailButton(string Text, string Url);

/// <summary>
/// Содержание письма — уже на языке получателя (аккаунты, шаг 1, 10.11.2026). Один и тот же текст идёт в HTML
/// (<see cref="MailLayout"/>) и в простой текст.
/// </summary>
public sealed record MailLetter(
    string Lang,
    string Subject,
    string Heading,
    IReadOnlyList<string> Paragraphs,
    MailButton? Button,
    string? Note,
    string? Preheader,
    string LinkFallback,
    string Footer,
    string Tagline);

/// <summary>Строки писем из SharedResource*.resx на языке получателя (не на языке текущей страницы).</summary>
public static class MailText
{
    private static readonly ResourceManager Resources =
        new("GesetzPortal.Web.Resources.SharedResource", typeof(SharedResource).Assembly);

    public static string Get(string lang, string key, params object[] args)
    {
        var culture = Culture(lang);
        var value = Resources.GetString(key, culture) ?? throw new InvalidOperationException($"Нет строки письма {key}");
        return args.Length == 0 ? value : string.Format(culture, value, args);
    }

    public static CultureInfo Culture(string lang) =>
        SupportedLanguages.IsSupported(lang) ? CultureInfo.GetCultureInfo(lang) : CultureInfo.GetCultureInfo("de");

    /// <summary>Время по Берлину для писем: «10.11.2026, 14:05».</summary>
    public static string BerlinTime(DateTimeOffset value) =>
        TimeZoneInfo.ConvertTime(value, TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin")).ToString("dd.MM.yyyy, HH:mm", CultureInfo.InvariantCulture);
}

/// <summary>Собирает письмо: HTML по шаблону сайта и простой текст.</summary>
public sealed class MailComposer(ILoggerFactory loggerFactory)
{
    // Свой маленький набор служб: буквы всех алфавитов — как есть, а не «&#1055;…» (письмо короче и читается в исходнике)
    private readonly IServiceProvider _services = new ServiceCollection()
        .AddSingleton(System.Text.Encodings.Web.HtmlEncoder.Create(System.Text.Unicode.UnicodeRanges.All))
        .AddSingleton(loggerFactory)
        .BuildServiceProvider();

    /// <summary>Письмо с общими частями (ссылка текстом, подвал) на языке <paramref name="lang"/>.</summary>
    public static MailLetter Letter(string lang, string subject, string heading, IReadOnlyList<string> paragraphs,
        MailButton? button = null, string? note = null) =>
        new(lang, subject, heading, paragraphs, button, note, paragraphs.FirstOrDefault(),
            MailText.Get(lang, "Mail_LinkFallback"), MailText.Get(lang, "Mail_Footer"), MailText.Get(lang, "Mail_Tagline"));

    public async Task<OutgoingMail> ComposeAsync(string to, string kind, MailLetter letter)
    {
        await using var renderer = new HtmlRenderer(_services, loggerFactory);
        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<MailLayout>(
                ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(MailLayout.Letter)] = letter }));
            return output.ToHtmlString();
        });
        return new OutgoingMail(to, letter.Subject, html, PlainText(letter), letter.Lang) { Kind = kind };
    }

    /// <summary>Та же суть простым текстом: заголовок, абзацы, ссылка, пояснение, подвал.</summary>
    public static string PlainText(MailLetter letter)
    {
        var text = new StringBuilder();
        text.AppendLine(letter.Heading).AppendLine();
        foreach (var p in letter.Paragraphs) text.AppendLine(p).AppendLine();
        if (letter.Button is { } button) text.AppendLine(button.Text + ":").AppendLine(button.Url).AppendLine();
        if (letter.Note is { Length: > 0 } note) text.AppendLine(note).AppendLine();
        text.AppendLine("-- ").AppendLine("GesetzPortal").AppendLine(letter.Footer).AppendLine(letter.Tagline);
        return text.ToString();
    }
}

/// <summary>
/// Очередь писем: страница кладёт письмо и сразу отвечает, отправка — в фоне. Так ответ на «Регистрация» и «Забыли пароль»
/// приходит за одно и то же время, есть аккаунт или нет (по времени ответа нельзя узнать, зарегистрирован ли адрес).
/// </summary>
public sealed class MailQueue(ILogger<MailQueue> logger)
{
    private readonly Channel<OutgoingMail> _channel = Channel.CreateBounded<OutgoingMail>(
        new BoundedChannelOptions(1_000) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    public void Enqueue(OutgoingMail mail)
    {
        if (!_channel.Writer.TryWrite(mail)) logger.LogError("Очередь писем переполнена: письмо «{Kind}» не отправлено", mail.Kind);
    }

    public ChannelReader<OutgoingMail> Reader => _channel.Reader;
}

/// <summary>Отправка писем из очереди; при сбое почтового сервера — три попытки с паузой.</summary>
public sealed class MailQueueWorker(MailQueue queue, IMailSender sender, ILogger<MailQueueWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var mail in queue.Reader.ReadAllAsync(stoppingToken))
        {
            for (var attempt = 1; attempt <= 3; attempt++)
            {
                try
                {
                    await sender.SendAsync(mail, stoppingToken);
                    break;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning("Письмо «{Kind}» не отправлено (попытка {Attempt}): {Error}", mail.Kind, attempt, ex.GetType().Name);
                    if (attempt < 3) await Task.Delay(TimeSpan.FromSeconds(5 * attempt), stoppingToken);
                }
            }
        }
    }
}
