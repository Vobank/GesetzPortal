using GesetzPortal.Core.Localization;
using GesetzPortal.Core.Packages;
using GesetzPortal.Infrastructure.Packages;
using Microsoft.AspNetCore.Antiforgery;

namespace GesetzPortal.Web.Packages;

/// <summary>
/// Действия с аккаунтом и пакетами (шаг h, 07.11.2026): формы страниц отправляются сюда (POST), после — переход на
/// обычную страницу (303). Каждая форма — с защитой от подделки (antiforgery): действия меняют данные аккаунта.
/// </summary>
public static class PackageEndpoints
{
    public static void Map(WebApplication app, PackageOptions options)
    {
        // «Задать уточняющий вопрос» без входа (09.11.2026): после входа ответ из памяти сохраняется делом — и сразу к нему.
        // GET — сюда ведёт возврат после входа; чужой номер не сработает: он должен совпасть с cookie этого браузера
        app.MapGet("/{lang}/konto/fragen/uebernehmen/{id}", async (string lang, string id, HttpContext context, CreditLedger ledger,
            GesetzPortal.Infrastructure.Cases.CaseStore cases, GesetzPortal.Web.Cases.PendingAnswers pending) =>
        {
            if (!options.Enabled || !SupportedLanguages.IsSupported(lang)) return Results.NotFound();
            if (await AccountSession.CurrentAsync(context, ledger, context.RequestAborted) is not { } account)
                return Results.Redirect($"/{lang}/konto/anmelden?zurueck={Uri.EscapeDataString($"/{lang}/konto/fragen/uebernehmen/{id}")}");
            if (pending.Take(context, id) is not { } saved)
                return Results.Redirect($"/{lang}/konto/fragen?abgelaufen=1");
            var created = await cases.CreateAsync(account.Id, saved.Language, saved.Answer, context.RequestAborted);
            return Results.Redirect($"/{lang}/konto/fragen/{created.Id:N}#nachfrage");
        });

        // Ссылка для входа на e-mail
        app.MapPost("/{lang}/konto-aktion/link-senden", (string lang, HttpContext context, CreditLedger ledger, LoginLinks links, IPackageMailer mailer,
                LoginLinkLimiter limiter) =>
            Guarded(context, lang, options, async form =>
            {
                var back = AccountSession.LocalReturn(form["zurueck"]);
                if (CreditLedger.NormalizeEmail(form["email"]) is not { } email)
                    return SeeOther(context, $"/{lang}/konto/anmelden?fehler=email{Back(back)}");
                // Ответ одинаковый, есть аккаунт или нет и сработал ли предел ссылок: по нему нельзя узнать чужой адрес
                if (limiter.TryAcquire(GesetzPortal.Web.Consultation.SecurityHeaders.ClientKey(context.Connection.RemoteIpAddress))
                    && await links.CreateAsync(email, context.RequestAborted) is { } token)
                {
                    // Адрес сайта — из настройки Seo:PublicBaseUrl, если задан: заголовок Host подделывается (проверка 08.11.2026)
                    var site = context.RequestServices.GetRequiredService<GesetzPortal.Web.Consultation.SeoOptions>().PublicBaseUrl is { Length: > 0 } configured
                        ? configured.TrimEnd('/') : $"{context.Request.Scheme}://{context.Request.Host}";
                    var url = $"{site}/{lang}/konto/anmelden/{token}{(back is null ? "" : "?zurueck=" + Uri.EscapeDataString(back))}";
                    await mailer.SendLoginLinkAsync(email, url, context.RequestAborted);
                    DevelopmentLoginLink.Remember(context, url); // только в Development: ссылка — прямо на странице
                }
                return SeeOther(context, $"/{lang}/konto/anmelden?gesendet=1");
            }));

        // Подтверждение входа: ссылка из письма открывает страницу с кнопкой, вход — только по нажатию (почтовые
        // программы сами открывают ссылки из писем для проверки — такой заход не должен тратить одноразовую ссылку)
        app.MapPost("/{lang}/konto-aktion/anmelden/{token}", (string lang, string token, HttpContext context, CreditLedger ledger, LoginLinks links) =>
            Guarded(context, lang, options, async form =>
            {
                if (await links.RedeemAsync(token, context.RequestAborted) is not { } email)
                    return SeeOther(context, $"/{lang}/konto/anmelden?fehler=link");
                var account = await ledger.SignInAsync(email, context.RequestAborted);
                AccountSession.SignIn(context, account);
                return SeeOther(context, AccountSession.LocalReturn(form["zurueck"]) ?? $"/{lang}/konto");
            }));

        app.MapPost("/{lang}/konto-aktion/abmelden", (string lang, HttpContext context, CreditLedger ledger) =>
            Guarded(context, lang, options, async _ =>
            {
                // «Выйти» — на всех устройствах: копии cookie перестают действовать (проверка безопасности 08.11.2026)
                if (await AccountSession.CurrentAsync(context, ledger, context.RequestAborted) is { } account)
                    await ledger.EndSessionsAsync(account.Id, context.RequestAborted);
                AccountSession.SignOut(context);
                return SeeOther(context, $"/{lang}");
            }));

        // «Zahlungspflichtig bestellen»: заказ с отметкой согласия → платёжный сервис (сейчас — тестовый банк)
        app.MapPost("/{lang}/konto-aktion/bestellen/{code}", (string lang, string code, HttpContext context, CreditLedger ledger,
            PackageOffer offer, IPaymentProvider payments) =>
            Guarded(context, lang, options, async form =>
            {
                if (offer.Find(code) is not { } package) return Results.NotFound();
                if (await AccountSession.CurrentAsync(context, ledger, context.RequestAborted) is not { } account)
                    return SeeOther(context, $"/{lang}/konto/anmelden?zurueck={Uri.EscapeDataString($"/{lang}/pakete/bestellen/{code}")}");
                if (form["verzicht"] != "1")
                    return SeeOther(context, $"/{lang}/pakete/bestellen/{code}?fehler=verzicht");
                var order = await ledger.CreateOrderAsync(account.Id, package, lang, payments.Name, context.RequestAborted);
                return SeeOther(context, payments.CheckoutUrl(order));
            }));

        // Тестовый банк: только он и только вне рабочего режима (в рабочем режиме пакеты не запускаются, Program.cs)
        app.MapPost("/{lang}/konto-aktion/testbank/{id:guid}/{step:regex(^(bezahlen|abbrechen)$)}", (string lang, Guid id, string step,
            HttpContext context, CreditLedger ledger, IWebHostEnvironment env) =>
            Guarded(context, lang, options, async _ =>
            {
                if (!env.IsDevelopment()) return Results.NotFound();
                if (await AccountSession.CurrentAsync(context, ledger, context.RequestAborted) is not { } account) return SeeOther(context, $"/{lang}/konto/anmelden");
                if (await ledger.FindOrderAsync(id, account.Id, context.RequestAborted) is not { PaymentProvider: TestPaymentProvider.ProviderName } order)
                    return Results.NotFound();
                if (step == "abbrechen")
                {
                    await ledger.CancelOrderAsync(order.Id, account.Id, context.RequestAborted);
                    return SeeOther(context, $"/{lang}/konto?abgebrochen=1");
                }
                await ledger.CompletePaymentAsync(order.Id, $"test-{order.Id:N}", context.RequestAborted);
                return SeeOther(context, $"/{lang}/konto?bezahlt={order.Id:N}");
            }));

        // «Widerruf bestätigen» (§ 356a Abs. 3 BGB) → подтверждение получения письмом (Abs. 4)
        app.MapPost("/{lang}/konto-aktion/widerruf/{id:guid}", (string lang, Guid id, HttpContext context, CreditLedger ledger,
            PackageOffer offer, IPackageMailer mailer) =>
            Guarded(context, lang, options, async form =>
            {
                if (await AccountSession.CurrentAsync(context, ledger, context.RequestAborted) is not { Email: { } email } account)
                    return SeeOther(context, $"/{lang}/konto/anmelden");
                var name = form["name"].ToString().Trim();
                if (name.Length == 0) return SeeOther(context, $"/{lang}/konto/widerruf/{id:N}?fehler=name");
                if (await ledger.WithdrawAsync(id, account.Id, name, context.RequestAborted) is not { } result)
                    return SeeOther(context, $"/{lang}/konto/widerruf/{id:N}");
                await mailer.SendWithdrawalReceiptAsync(email, lang, WithdrawalText(offer, lang, result, email), context.RequestAborted);
                return SeeOther(context, $"/{lang}/konto/widerruf/{id:N}");
            }));

        app.MapPost("/{lang}/konto-aktion/loeschen", (string lang, HttpContext context, CreditLedger ledger) =>
            Guarded(context, lang, options, async form =>
            {
                if (await AccountSession.CurrentAsync(context, ledger, context.RequestAborted) is not { Id: var id }) return SeeOther(context, $"/{lang}/konto/anmelden");
                if (form["bestaetigt"] != "1") return SeeOther(context, $"/{lang}/konto?fehler=loeschen#loeschen");
                await ledger.DeleteAccountAsync(id, context.RequestAborted);
                AccountSession.SignOut(context);
                return SeeOther(context, $"/{lang}/konto/anmelden?geloescht=1");
            }));

        // Удалить «дело» (Q28): после подтверждения на странице «Удалить? Это нельзя отменить.» — сразу и целиком
        app.MapPost("/{lang}/konto-aktion/fall-loeschen/{id:guid}", (string lang, Guid id, HttpContext context,
                GesetzPortal.Infrastructure.Cases.CaseStore cases, CreditLedger ledger) =>
            Guarded(context, lang, options, async _ =>
            {
                if (await AccountSession.CurrentAsync(context, ledger, context.RequestAborted) is not { Id: var account }) return SeeOther(context, $"/{lang}/konto/anmelden");
                await cases.DeleteAsync(account, id, context.RequestAborted);
                return SeeOther(context, $"/{lang}/konto/fragen?geloescht=1");
            }));
    }

    /// <summary>Текст подтверждения отзыва: содержание заявления, дата и время получения (§ 356a Abs. 4 BGB).</summary>
    public static string WithdrawalText(PackageOffer offer, string lang, WithdrawalResult result, string email) =>
        $"{offer.Text(lang, "withdrawTitle")}: {result.Order.WithdrawalName}, {offer.Text(lang, "withdrawContract")} {result.Order.Id:N} " +
        $"({offer.Text(lang, $"packageName_{result.Order.PackageCode}")}). " +
        offer.Text(lang, "withdrawDone", BerlinTime(result.Order.WithdrawnAt!.Value), email, result.UnusedCredits, offer.Money(result.RefundCents, lang));

    /// <summary>Дата и время по Берлину: «07.11.2026, 21:05».</summary>
    public static string BerlinTime(DateTimeOffset value) =>
        TimeZoneInfo.ConvertTime(value, TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin")).ToString("dd.MM.yyyy, HH:mm");

    private static string Back(string? back) => back is null ? "" : "&zurueck=" + Uri.EscapeDataString(back);

    private static IResult SeeOther(HttpContext context, string location)
    {
        context.Response.Headers.Location = location;
        return Results.StatusCode(StatusCodes.Status303SeeOther);
    }

    /// <summary>Пакеты включены, язык известен, форма с защитой от подделки — тогда действие.</summary>
    private static async Task<IResult> Guarded(HttpContext context, string lang, PackageOptions options, Func<IFormCollection, Task<IResult>> action)
    {
        if (!options.Enabled || !SupportedLanguages.IsSupported(lang)) return Results.NotFound();
        try
        {
            await context.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context);
        }
        catch (AntiforgeryValidationException)
        {
            return Results.BadRequest();
        }
        return await action(await context.Request.ReadFormAsync(context.RequestAborted));
    }
}
