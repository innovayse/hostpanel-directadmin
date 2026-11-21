using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Application;

/// <summary>Telling the host how a client signs in to an account.</summary>
public sealed class DirectAdminLoginDetailsTests
{
    /// <summary>Gets the harness the test runs on.</summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>The details carry the user name, the domain, the account address and the sign in page of the panel, and no password.</summary>
    [Fact]
    public async Task GetLoginDetailsAsync_ExistingAccount_ReportsHowToSignIn()
    {
        Harness.Panel.AddAccount("acme01", "shop.example.test");

        var result = await Harness.Provider.GetLoginDetailsAsync(ProviderHarness.Account("acme01"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.NotNull(result.Value);
        Assert.Equal("acme01", result.Value.Username);
        Assert.Null(result.Value.Password);
        Assert.Equal("shop.example.test", result.Value.Domain);
        Assert.Equal("192.0.2.20", result.Value.ServerIp);
        Assert.Equal("https://da.example.test:2222/", result.Value.LoginUrl);
    }

    /// <summary>The read asks for no login key and never reveals a credential of the server.</summary>
    [Fact]
    public async Task GetLoginDetailsAsync_ExistingAccount_ReadsOnlyAndHoldsNoCredential()
    {
        Harness.Panel.AddAccount("acme01");

        var result = await Harness.Provider.GetLoginDetailsAsync(ProviderHarness.Account("acme01"), CancellationToken.None);

        Assert.Equal(0, Harness.Panel.Count("CMD_API_LOGIN_KEYS"));
        Assert.DoesNotContain(FakeDirectAdminPanel.ResellerSecret, result.ToString(), StringComparison.Ordinal);
    }

    /// <summary>An account the panel does not hold is a missing account.</summary>
    [Fact]
    public async Task GetLoginDetailsAsync_UnknownAccount_IsNotFound()
    {
        var result = await Harness.Provider.GetLoginDetailsAsync(ProviderHarness.Account("ghost99"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>A server whose host name cannot be called is refused before any request.</summary>
    [Fact]
    public async Task GetLoginDetailsAsync_UnusableServer_IsRefused()
    {
        var server = new PanelServerConnection(7, "server-one", "da.example.test/path", "192.0.2.10", null, true, FakeDirectAdminPanel.ResellerName, null, FakeDirectAdminPanel.ResellerSecret);

        var result = await Harness.Provider.GetLoginDetailsAsync(new PanelAccountContext(server, ProviderHarness.Service("acme01")), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(Harness.Panel.Requests);
    }

    /// <summary>The details pass the contract checks of the SDK, and an unknown account is not found without throwing.</summary>
    [Fact]
    public async Task GetLoginDetailsAsync_FollowsTheContract()
    {
        Harness.Panel.AddAccount("acme01");

        var result = await ProvisioningContract.AssertLoginDetailsAreReadableAsync(Harness.Provider, ProviderHarness.Account("acme01"), CancellationToken.None);
        await ProvisioningContract.AssertUnknownAccountLoginIsNotFoundAsync(Harness.Provider, ProviderHarness.Account("ghost99"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
    }
}
