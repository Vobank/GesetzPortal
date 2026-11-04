using GesetzPortal.Web.Consultation;

namespace GesetzPortal.Tests.Web;

/// <summary>Защита от ботов и заголовки безопасности (D30).</summary>
public class SecurityTests
{
    [Theory]
    [InlineData("/ru/suchen", "POST", "suche")]
    [InlineData("/ru/suche/Ab3xYz012345", "GET", "suche")]
    [InlineData("/ru/suche", "GET", "suche")]
    [InlineData("/ru/fehler-senden", "POST", "fehler")]
    [InlineData("/ru/gesetze/bgb/573", "GET", null)]       // чтение не ограничивается
    [InlineData("/ru/fehler", "GET", null)]
    [InlineData("/ru/suchen", "GET", null)]
    public void Only_search_and_error_reports_are_rate_limited(string path, string method, string? kind) =>
        Assert.Equal(kind, SecurityHeaders.Kind(path, method));

    // D39: Caddy в сети Docker (172.x) — его X-Forwarded-For принимается; внешний адрес — нет
    [Theory]
    [InlineData("172.18.0.5", true)]
    [InlineData("10.1.2.3", true)]
    [InlineData("192.168.1.10", true)]
    [InlineData("127.0.0.1", true)]
    [InlineData("203.0.113.7", false)]
    [InlineData("8.8.8.8", false)]
    public void Forwarded_headers_are_trusted_only_from_local_and_private_networks(string proxy, bool trusted)
    {
        var options = SecurityHeaders.ForwardedOptions();
        var address = System.Net.IPAddress.Parse(proxy);
        var known = options.KnownProxies.Contains(address) || options.KnownIPNetworks.Any(n => n.Contains(address));
        Assert.Equal(trusted, known);
    }

    [Fact]
    public void Content_security_policy_allows_only_own_resources()
    {
        Assert.Contains("script-src 'self';", SecurityHeaders.ContentSecurityPolicy);
        Assert.DoesNotContain("unsafe-inline", SecurityHeaders.ContentSecurityPolicy);
        Assert.Contains("frame-ancestors 'none'", SecurityHeaders.ContentSecurityPolicy);
    }
}
