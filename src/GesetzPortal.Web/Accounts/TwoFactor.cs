using QRCoder;

namespace GesetzPortal.Web.Accounts;

/// <summary>Двухфакторный вход (D73): адрес otpauth для приложений-аутентификаторов и QR-код картинкой (у нас, без внешних сервисов).</summary>
public static class TwoFactor
{
    public const int RecoveryCodeCount = 10;

    /// <summary>otpauth://totp/GesetzPortal:адрес?secret=…&amp;issuer=GesetzPortal&amp;digits=6 — так понимают все приложения.</summary>
    public static string OtpAuthUri(string email, string key) =>
        $"otpauth://totp/{Uri.EscapeDataString("GesetzPortal:" + email)}?secret={key}&issuer=GesetzPortal&digits=6";

    /// <summary>QR-код картинкой PNG в самой странице (data:) — политика безопасности сайта такие картинки разрешает.</summary>
    public static string QrDataUri(string email, string key) =>
        "data:image/png;base64," + Convert.ToBase64String(PngByteQRCodeHelper.GetQRCode(OtpAuthUri(email, key), QRCodeGenerator.ECCLevel.M, 6));
}
