using GesetzPortal.Core.Localization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Localization;

namespace GesetzPortal.Web.Localization;

/// <summary>
/// Язык страницы — только из адреса: "/ru/gesetze/bgb" → ru. Заголовок Accept-Language и cookie
/// язык не меняют: одна и та же ссылка у всех открывается одинаково (это важно и для поисковиков).
/// Для страницы ошибки 404 берётся исходный адрес запроса.
/// </summary>
public sealed class PathCultureProvider : RequestCultureProvider
{
    public override Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext)
    {
        var path = httpContext.Features.Get<IStatusCodeReExecuteFeature>()?.OriginalPath ?? httpContext.Request.Path.Value;
        var language = SupportedLanguages.FromPath(path);
        return Task.FromResult(language is null ? null : new ProviderCultureResult(language.Code));
    }
}
