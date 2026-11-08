using GesetzPortal.Web.Packages;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;

namespace GesetzPortal.Tests.Packages;

/// <summary>
/// Ссылка для входа на странице — только в Development (задание владельца 08.11.2026, п. 4: «в рабочем режиме — никогда;
/// закрепи тестом»).
/// </summary>
public class DevelopmentLoginLinkTests
{
    private sealed class Env(string name) : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "GesetzPortal.Web";
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static readonly IDataProtectionProvider Keys = new ServiceCollection().AddDataProtection().Services
        .BuildServiceProvider().GetRequiredService<IDataProtectionProvider>();

    private static DefaultHttpContext Context(string environment, string? cookie = null)
    {
        var services = new ServiceCollection()
            .AddSingleton<IWebHostEnvironment>(new Env(environment))
            .AddSingleton(Keys)
            .BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Host = new HostString("localhost", 5161);
        if (cookie is not null) context.Request.Headers.Cookie = $"{DevelopmentLoginLink.Cookie}={cookie}";
        return context;
    }

    private static string? SetCookieValue(HttpContext context) =>
        context.Response.Headers.SetCookie.Select(c => c!).FirstOrDefault(c => c.StartsWith(DevelopmentLoginLink.Cookie + "=", StringComparison.Ordinal))
            ?.Split(';')[0][(DevelopmentLoginLink.Cookie.Length + 1)..];

    private const string Url = "http://localhost:5161/ru/konto/anmelden/abc";

    [Fact]
    public void Development_shows_the_link_once()
    {
        var send = Context("Development");
        DevelopmentLoginLink.Remember(send, Url);
        var cookie = SetCookieValue(send);
        Assert.False(string.IsNullOrEmpty(cookie));
        Assert.DoesNotContain("abc", cookie);                                // в cookie зашифровано

        Assert.Equal(Url, DevelopmentLoginLink.Take(Context("Development", cookie)));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Outside_development_the_link_is_never_stored_or_shown(string environment)
    {
        var send = Context(environment);
        DevelopmentLoginLink.Remember(send, Url);
        Assert.Null(SetCookieValue(send));

        // Даже настоящая cookie из разработки в рабочем режиме не показывается
        var dev = Context("Development");
        DevelopmentLoginLink.Remember(dev, Url);
        Assert.Null(DevelopmentLoginLink.Take(Context(environment, SetCookieValue(dev))));
    }

    [Fact]
    public void Forged_or_foreign_link_is_not_shown()
    {
        Assert.Null(DevelopmentLoginLink.Take(Context("Development", "forged")));
        var dev = Context("Development");
        DevelopmentLoginLink.Remember(dev, "https://evil.example/ru/konto/anmelden/abc");
        Assert.Null(DevelopmentLoginLink.Take(Context("Development", SetCookieValue(dev))));
    }
}
