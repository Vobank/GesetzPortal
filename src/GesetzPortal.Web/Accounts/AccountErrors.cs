using GesetzPortal.Infrastructure.Accounts;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;

namespace GesetzPortal.Web.Accounts;

/// <summary>Ошибки Identity — понятными словами на языке страницы (D73).</summary>
public static class AccountErrors
{
    public static string Message(IStringLocalizer<SharedResource> t, IEnumerable<IdentityError> errors)
    {
        var codes = errors.Select(e => e.Code).ToHashSet();
        if (codes.Contains("PasswordTooShort")) return t["Acc_PasswordTooShort"];
        if (codes.Contains(AccountPasswordValidator.TooLongCode)) return t["Acc_PasswordTooLong"];
        if (codes.Contains(AccountPasswordValidator.LikeEmailCode)) return t["Acc_PasswordLikeEmail"];
        if (codes.Contains(AccountPasswordValidator.CommonCode)) return t["Acc_PasswordCommon"];
        if (codes.Contains("InvalidToken")) return t["Acc_LinkInvalid"];
        return t["Acc_Error"];
    }
}
