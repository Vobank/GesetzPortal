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

    [Fact]
    public void Content_security_policy_allows_only_own_resources()
    {
        Assert.Contains("script-src 'self';", SecurityHeaders.ContentSecurityPolicy);
        Assert.DoesNotContain("unsafe-inline", SecurityHeaders.ContentSecurityPolicy);
        Assert.Contains("frame-ancestors 'none'", SecurityHeaders.ContentSecurityPolicy);
    }
}
