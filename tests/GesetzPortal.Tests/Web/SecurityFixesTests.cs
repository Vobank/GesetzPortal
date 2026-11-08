using System.Net;
using GesetzPortal.Infrastructure.Packages;
using GesetzPortal.Web.Consultation;
using GesetzPortal.Web.Packages;
using Microsoft.AspNetCore.Http;

namespace GesetzPortal.Tests.Web;

/// <summary>Исправления по проверке безопасности перед запуском (08.11.2026, D67).</summary>
public class SecurityFixesTests
{
    private sealed class ManualTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    // Регистр букв в адресе не обходит ограничения частоты: маршруты его не различают
    [Theory]
    [InlineData("/de/SUCHEN", "POST", "suche")]
    [InlineData("/ru/Suche/Ab3xYz012345", "GET", "suche")]
    [InlineData("/de/Fehler-Senden", "POST", "fehler")]
    public void Rate_limit_kind_ignores_letter_case(string path, string method, string kind) =>
        Assert.Equal(kind, SecurityHeaders.Kind(path, method));

    // IPv6: одна сеть /64 — один посетитель (адрес внутри неё меняется на каждый запрос)
    [Theory]
    [InlineData("2001:db8:1:2:aaaa:bbbb:cccc:dddd", "2001:db8:1:2::/64")]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2::/64")]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData("::ffff:203.0.113.7", "203.0.113.7")]
    public void Client_key_groups_ipv6_by_64_network(string address, string expected) =>
        Assert.Equal(expected, SecurityHeaders.ClientKey(IPAddress.Parse(address)));

    [Fact]
    public void Client_key_without_address_is_a_dash() => Assert.Equal("-", SecurityHeaders.ClientKey(null));

    // Возврат после входа: табуляция и перевод строки браузер выбрасывает — «/\t/evil.example» стал бы чужим сайтом
    [Theory]
    [InlineData("/ru/konto", "/ru/konto")]
    [InlineData("/\t/evil.example", null)]
    [InlineData("/\n/evil.example", null)]
    [InlineData("/ru/x y", null)]
    [InlineData("//evil.example", null)]
    [InlineData("/\\evil.example", null)]
    [InlineData("https://evil.example", null)]
    public void Return_path_after_login_is_local_without_control_characters(string path, string? expected) =>
        Assert.Equal(expected, AccountSession.LocalReturn(path));

    // Бесплатные ответы — один раз на адрес: «+метка», регистр и точки Gmail дают тот же адрес
    [Theory]
    [InlineData("Anna@Example.de", "anna@example.de")]
    [InlineData("anna+1@example.de", "anna@example.de")]
    [InlineData("a.n.n.a@gmail.com", "anna@gmail.com")]
    [InlineData("A.nna+x@GoogleMail.com", "anna@gmail.com")]
    [InlineData("a.nna@example.de", "a.nna@example.de")]  // точки важны у всех, кроме Gmail
    public void Canonical_email_for_free_answers(string email, string expected) =>
        Assert.Equal(expected, CreditLedger.CanonicalEmail(email));

    [Fact]
    public void Email_hash_is_sha256_hex_of_the_canonical_address()
    {
        var hash = CreditLedger.EmailHash("Anna+test@example.de");
        Assert.Equal(64, hash.Length);
        Assert.Equal(hash, CreditLedger.EmailHash("anna@example.de"));
        Assert.DoesNotContain("anna", hash);
    }

    // Рассылка ссылок для входа: не больше 10 в час с одного подключения и 200 в час на весь сайт
    [Fact]
    public void Login_links_are_limited_per_client_and_globally()
    {
        var time = new ManualTime(new DateTimeOffset(2026, 11, 8, 12, 0, 0, TimeSpan.Zero));
        var limiter = new LoginLinkLimiter(time);
        for (var i = 0; i < LoginLinkLimiter.PerClientPerHour; i++) Assert.True(limiter.TryAcquire("a"));
        Assert.False(limiter.TryAcquire("a"));
        Assert.True(limiter.TryAcquire("b"));
        for (var i = 1; i < LoginLinkLimiter.GlobalPerHour - LoginLinkLimiter.PerClientPerHour; i++) Assert.True(limiter.TryAcquire("c" + i));
        Assert.False(limiter.TryAcquire("новый"));            // общий предел на сайт
        time.Now = time.Now.AddHours(1);
        Assert.True(limiter.TryAcquire("a"));
        Assert.True(limiter.TryAcquire("новый"));
    }

    // Редакция — только для этого компьютера по адресу соединения: «X-Forwarded-For: 127.0.0.1» из сети не помогает
    [Fact]
    public void Editorial_uses_the_connection_address_not_the_forwarded_one()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("127.0.0.1");   // уже подменён по X-Forwarded-For
        context.Items["gp-connection-address"] = IPAddress.Parse("192.168.1.20");
        Assert.Equal(IPAddress.Parse("192.168.1.20"), SecurityHeaders.ConnectionAddress(context));

        var direct = new DefaultHttpContext();
        direct.Connection.RemoteIpAddress = IPAddress.Loopback;
        Assert.Equal(IPAddress.Loopback, SecurityHeaders.ConnectionAddress(direct));
    }

    // Консультация, пакеты и редакция выключены, если настройки нет (сервер с другим именем окружения)
    [Fact]
    public void Risky_switches_are_off_by_default()
    {
        Assert.False(new QuestionPageOptions().Enabled);
        Assert.False(new PackageOptions().Enabled);
        Assert.False(new GesetzPortal.Web.Editorial.EditorialOptions().Enabled);
    }
}
