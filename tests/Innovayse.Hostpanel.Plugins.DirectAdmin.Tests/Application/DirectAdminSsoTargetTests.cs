using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Application;

/// <summary>The page of the panel a single sign on link opens on.</summary>
public sealed class DirectAdminSsoTargetTests
{
    /// <summary>Gets the harness the test runs on.</summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>Asks for a link with a target and returns the redirect the key was created with.</summary>
    /// <param name="target">The target the host sends, or <see langword="null"/>.</param>
    /// <returns>The <c>redirect-url</c> of the key command.</returns>
    private async Task<string> RedirectFor(string? target)
    {
        Harness.Panel.AddAccount("acme01");
        var context = new PanelSsoContext(ProviderHarness.Server(), ProviderHarness.Service("acme01"), null) { TargetPath = target };

        await Harness.Provider.CreateSsoLinkAsync(context, CancellationToken.None);

        return Harness.Panel.Requests.Single(request => request.Command == "CMD_API_LOGIN_KEYS").Form["redirect-url"];
    }

    /// <summary>A plain path on the panel becomes the page the key redirects to.</summary>
    [Fact]
    public async Task CreateSsoLinkAsync_PlainTarget_IsTheRedirect()
    {
        Assert.Equal("/user/email/accounts", await RedirectFor("/user/email/accounts"));
    }

    /// <summary>No target opens the landing page.</summary>
    [Fact]
    public async Task CreateSsoLinkAsync_NoTarget_OpensTheLandingPage()
    {
        Assert.Equal("/", await RedirectFor(null));
    }

    /// <summary>A target that names another host, a scheme, a parent directory or carries a query is dropped and the landing page opens.</summary>
    /// <param name="target">The target the host sends.</param>
    [Theory]
    [InlineData("https://evil.example/")]
    [InlineData("//evil.example/")]
    [InlineData("/\\evil.example")]
    [InlineData("/../etc")]
    [InlineData("/user?x=1")]
    [InlineData("/user#frag")]
    [InlineData("user/email")]
    [InlineData("")]
    public async Task CreateSsoLinkAsync_UnsafeTarget_OpensTheLandingPage(string target)
    {
        Assert.Equal("/", await RedirectFor(target));
    }
}
