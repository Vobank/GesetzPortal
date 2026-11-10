using GesetzPortal.Core.Localization;
using GesetzPortal.Core.Packages;
using GesetzPortal.Infrastructure.Packages;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;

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

        // Passkeys (D73): параметры для navigator.credentials.create / get — их запрашивает passkey.js (POST с защитой от
        // подделки в заголовке), ответ браузера уходит обычной формой страницы
        app.MapPost("/{lang}/konto-aktion/passkey-erstellen-optionen", (string lang, HttpContext context, CreditLedger ledger,
                SignInManager<GesetzPortal.Infrastructure.Accounts.AccountUser> signIn) =>
            GuardedJson(context, lang, options, async () =>
            {
                if (await AccountSession.CurrentAsync(context, ledger, context.RequestAborted) is not { Email: { } email } account)
                    return Results.Unauthorized();
                var json = await signIn.MakePasskeyCreationOptionsAsync(new PasskeyUserEntity { Id = account.Id.ToString(), Name = email, DisplayName = email });
                return Results.Content(json, "application/json");
            }));
        app.MapPost("/{lang}/konto-aktion/passkey-anmelden-optionen", (string lang, HttpContext context,
                SignInManager<GesetzPortal.Infrastructure.Accounts.AccountUser> signIn) =>
            GuardedJson(context, lang, options, async () =>
                Results.Content(await signIn.MakePasskeyRequestOptionsAsync(null), "application/json")));

        // «Выйти» — на этом устройстве (D73); «Выйти на всех устройствах» — отдельной кнопкой в «Безопасности»
        app.MapPost("/{lang}/konto-aktion/abmelden", (string lang, HttpContext context, SignInManager<GesetzPortal.Infrastructure.Accounts.AccountUser> signIn) =>
            Guarded(context, lang, options, async _ =>
            {
                await signIn.SignOutAsync();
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

        // «Скачать мои данные» (D73; Art. 15, 20 DSGVO) — один файл JSON; POST с защитой от подделки
        app.MapPost("/{lang}/konto-aktion/daten-export", (string lang, HttpContext context, CreditLedger ledger,
                UserManager<GesetzPortal.Infrastructure.Accounts.AccountUser> users, GesetzPortal.Web.Accounts.AccountDataExport export) =>
            Guarded(context, lang, options, async _ =>
            {
                if (await AccountSession.CurrentAsync(context, ledger, context.RequestAborted) is not { } account
                    || await users.FindByIdAsync(account.Id.ToString()) is not { } user)
                    return SeeOther(context, $"/{lang}/konto/anmelden");
                var file = await export.CreateAsync(user, context.RequestAborted);
                context.Response.Headers.CacheControl = "no-store";
                return Results.File(file, "application/json", $"gesetzportal-daten-{DateTime.UtcNow:yyyy-MM-dd}.json");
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

    /// <summary>Запрос скрипта без формы (passkeys): пакеты включены, язык известен, защита от подделки — в заголовке.</summary>
    private static async Task<IResult> GuardedJson(HttpContext context, string lang, PackageOptions options, Func<Task<IResult>> action)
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
        return await action();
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
