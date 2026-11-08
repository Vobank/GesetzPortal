using GesetzPortal.Infrastructure.Editorial;

namespace GesetzPortal.Web.Editorial;

/// <summary>
/// Цифры, которые надо проверить (D69): результат <see cref="FigureCheck"/> в памяти, обновляется раз в час в фоне. По нему
/// у текстов с такой цифрой снимается пометка «проверено редакцией» (<see cref="EditorialRepository.Reviews"/>), а страница
/// редакции показывает список. Нет базы — список пуст, сайт работает.
/// </summary>
public sealed class FigureFlags(IServiceScopeFactory scopes, TimeProvider time, ILogger<FigureFlags> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    private volatile IReadOnlyList<FigureIssue> _issues = [];
    private volatile IReadOnlySet<(string Kind, string Id)> _texts = new HashSet<(string, string)>();

    public IReadOnlyList<FigureIssue> Issues => _issues;

    /// <summary>Тексты (вид, ключ), у которых пометка «проверено» не показывается.</summary>
    public IReadOnlySet<(string Kind, string Id)> FlaggedTexts() => _texts;

    /// <summary>Сверить сейчас (страница редакции — всегда свежий список).</summary>
    public async Task<IReadOnlyList<FigureIssue>> RefreshAsync(CancellationToken ct)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var check = scope.ServiceProvider.GetRequiredService<FigureCheck>();
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin")).DateTime);
            var issues = await check.CheckAsync(FigureRegistry.Load(), today, ct);
            _issues = issues;
            _texts = FigureCheck.Texts(issues);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Сверка цифр с законами не удалась: {Error}", ex.GetType().Name);
        }
        return _issues;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await RefreshAsync(stoppingToken);
            try { await Task.Delay(Interval, time, stoppingToken); }
            catch (OperationCanceledException) { return; }
        }
    }
}
