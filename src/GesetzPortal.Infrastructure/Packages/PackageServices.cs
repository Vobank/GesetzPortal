using GesetzPortal.Core.Packages;
using Microsoft.Extensions.Logging;

namespace GesetzPortal.Infrastructure.Packages;

/// <summary>
/// Письма покупателю: ссылка для входа и подтверждение получения отзыва (§ 356a Abs. 4 BGB — «на долговечном носителе»,
/// то есть письмом). Почтового сервиса пока нет (ничего не регистрируем без согласия владельца).
/// </summary>
public interface IPackageMailer
{
    Task SendLoginLinkAsync(string email, string url, CancellationToken ct);

    Task SendWithdrawalReceiptAsync(string email, string lang, string text, CancellationToken ct);
}

/// <summary>
/// Только для разработки: письмо не отправляется, ссылка и текст — в журнал сайта. В рабочем режиме сайт с этой
/// заглушкой не запускает пакеты (проверка в Program.cs).
/// </summary>
public sealed class DevelopmentLogMailer(ILogger<DevelopmentLogMailer> logger) : IPackageMailer
{
    public Task SendLoginLinkAsync(string email, string url, CancellationToken ct)
    {
        logger.LogInformation("Разработка, письмо не отправлено. Вход для {Email}: {Url}", email, url);
        return Task.CompletedTask;
    }

    public Task SendWithdrawalReceiptAsync(string email, string lang, string text, CancellationToken ct)
    {
        logger.LogInformation("Разработка, письмо не отправлено. Подтверждение отзыва для {Email}: {Text}", email, text);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Платёжный сервис. Сейчас — только <see cref="TestPaymentProvider"/> (решение владельца 07.11.2026: «оплата — только
/// заглушка в коде, никаких аккаунтов у платёжных сервисов»). Настоящий (Stripe Checkout или Merchant of Record, Q4)
/// подключается этим же интерфейсом: страница оплаты сервиса и уведомление об оплате → <see cref="CreditLedger.CompletePaymentAsync"/>.
/// </summary>
public interface IPaymentProvider
{
    /// <summary>Код в заказе: "test".</summary>
    string Name { get; }

    /// <summary>Куда отправить покупателя оплачивать.</summary>
    string CheckoutUrl(PackageOrder order);
}

/// <summary>«Тестовый банк» на самом сайте: кнопки «оплатить» и «отменить», настоящих денег нет.</summary>
public sealed class TestPaymentProvider : IPaymentProvider
{
    public const string ProviderName = "test";

    public string Name => ProviderName;

    public string CheckoutUrl(PackageOrder order) => $"/{order.Language}/pakete/testbank/{order.Id:N}";
}
