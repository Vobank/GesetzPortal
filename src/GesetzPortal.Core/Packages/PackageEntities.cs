namespace GesetzPortal.Core.Packages;

/// <summary>
/// Аккаунт посетителя для платных пакетов консультаций (шаг h, 07.11.2026): только e-mail, без пароля и имени — вход по
/// ссылке из письма. После удаления аккаунта e-mail стирается (<see cref="Email"/> = null), а заказы и квитанции остаются
/// без адреса — срок их хранения (§ 147 AO?) — вопрос к налоговому консультанту.
/// </summary>
public sealed class CustomerAccount
{
    public Guid Id { get; set; }

    /// <summary>E-mail в нижнем регистре; null — аккаунт удалён.</summary>
    public string? Email { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }

    /// <summary>
    /// Версия входа: «Выйти» увеличивает её — все копии cookie входа (другие устройства) перестают действовать
    /// (проверка безопасности 08.11.2026).
    /// </summary>
    public int SessionVersion { get; set; }
}

/// <summary>
/// Бесплатные ответы уже выданы этому адресу (проверка безопасности 08.11.2026): только SHA-256 от приведённого адреса
/// (нижний регистр, без «+метки», у Gmail — без точек), без самого адреса. Остаётся и после удаления аккаунта — иначе
/// «удалить → войти снова» или «имя+1@…» дают бесплатные ответы по кругу. [Срок хранения — вопрос юристу, E19.]
/// </summary>
public sealed class FreeGrantClaim
{
    public long Id { get; set; }
    public required string EmailHash { get; set; }
    public DateTimeOffset ClaimedAt { get; set; }
}

/// <summary>Вид записи в журнале консультаций.</summary>
public enum CreditEntryKind
{
    /// <summary>Бесплатные консультации после первого входа.</summary>
    FreeGrant,

    /// <summary>Оплаченный пакет.</summary>
    Purchase,

    /// <summary>Списание за консультацию (до вызова модели).</summary>
    Consumption,

    /// <summary>Возврат списания: ответа не было (отказ, модель недоступна, ненадёжный ответ).</summary>
    Refund,

    /// <summary>Отзыв договора (Widerruf, § 356a BGB): неиспользованные консультации пакета сняты.</summary>
    Withdrawal,
}

/// <summary>
/// Запись журнала консультаций. Журнал только дополняется (ничего не правится и не удаляется): остаток — сумма
/// <see cref="Credits"/>. Текст вопроса не хранится.
/// </summary>
public sealed class CreditEntry
{
    public long Id { get; set; }

    public Guid AccountId { get; set; }

    public CreditEntryKind Kind { get; set; }

    /// <summary>Плюс — начислено, минус — списано.</summary>
    public int Credits { get; set; }

    /// <summary>Заказ, к которому относится запись (покупка, отзыв).</summary>
    public Guid? OrderId { get; set; }

    /// <summary>Пояснение без личных данных: статус консультации, «нет ответа» и т. п.</summary>
    public string? Note { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

public enum PackageOrderStatus
{
    /// <summary>Заказ оформлен («zahlungspflichtig bestellen»), оплата не пришла.</summary>
    Pending,

    Paid,

    /// <summary>Оплата отменена до списания денег.</summary>
    Cancelled,

    /// <summary>Договор отозван (Widerruf).</summary>
    Withdrawn,
}

/// <summary>
/// Заказ пакета. Цена, число консультаций и версия текстов (кнопка, право отзыва) копируются в заказ в момент нажатия
/// «zahlungspflichtig bestellen» — чтобы потом было видно, на каких условиях заключён договор.
/// </summary>
public sealed class PackageOrder
{
    public Guid Id { get; set; }

    public Guid AccountId { get; set; }

    /// <summary>Код пакета из packages.json: "klein".</summary>
    public required string PackageCode { get; set; }

    public int Credits { get; set; }

    /// <summary>Цена с НДС, в центах.</summary>
    public int PriceCents { get; set; }

    public required string Currency { get; set; }

    /// <summary>Ставка НДС в процентах на момент заказа (0 — при Kleinunternehmerregelung).</summary>
    public int VatPercent { get; set; }

    /// <summary>Платёжный сервис: "test" — тестовый банк в коде, без внешнего аккаунта.</summary>
    public required string PaymentProvider { get; set; }

    /// <summary>Номер платежа у платёжного сервиса.</summary>
    public string? PaymentReference { get; set; }

    /// <summary>Язык страницы заказа ("ru").</summary>
    public required string Language { get; set; }

    /// <summary>Версия текстов packages.json, показанных при заказе.</summary>
    public required string TermsVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// Когда покупатель поставил отметку: согласен, что консультации начнутся до конца срока отзыва, и знает, что право
    /// отзыва гаснет после полного оказания услуги (§ 356 Abs. 5 Nr. 2 BGB).
    /// </summary>
    public DateTimeOffset? WaiverAcceptedAt { get; set; }

    public DateTimeOffset? PaidAt { get; set; }

    /// <summary>Номер квитанции — по порядку, без пропусков, выдаётся при оплате.</summary>
    public int? ReceiptNumber { get; set; }

    public PackageOrderStatus Status { get; set; }

    /// <summary>Когда получен отзыв через «Vertrag widerrufen» (§ 356a BGB).</summary>
    public DateTimeOffset? WithdrawnAt { get; set; }

    /// <summary>Имя из формы отзыва (§ 356a Abs. 2 Nr. 1 BGB).</summary>
    public string? WithdrawalName { get; set; }

    /// <summary>Сумма к возврату при отзыве, в центах (расчёт — вопрос к юристу, § 357a BGB).</summary>
    public int? RefundCents { get; set; }
}

/// <summary>
/// Ссылка для входа из письма. Хранится только хеш (SHA-256) кода из ссылки; ссылка одноразовая и действует недолго.
/// </summary>
public sealed class LoginToken
{
    public long Id { get; set; }

    public required string Email { get; set; }

    public required string TokenHash { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? UsedAt { get; set; }
}
