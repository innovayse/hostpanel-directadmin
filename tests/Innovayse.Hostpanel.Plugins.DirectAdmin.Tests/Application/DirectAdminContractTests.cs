using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Application;

/// <summary>
/// The promises of <see cref="IProvisioningPanelPlugin"/> that the compiler cannot see, checked with the SDK's own
/// <see cref="ProvisioningContract"/> against a fake panel whose suspend command toggles, like the real one.
/// </summary>
public sealed class DirectAdminContractTests
{
    /// <summary>Gets the harness the test runs on.</summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>A repeated create creates once and answers the same reference.</summary>
    [Fact]
    public async Task Create_Repeated_CreatesOnceAndKeepsTheReference()
    {
        var first = await ProvisioningContract.AssertCreateIsIdempotentAsync(Harness.Provider, ProviderHarness.Create(), 3, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal("acme01", first.ProvisioningRef);
        Assert.Equal(1, Harness.Panel.Count("CMD_API_ACCOUNT_USER"));
    }

    /// <summary>A repeated suspend suspends once: the toggle is not sent again.</summary>
    [Fact]
    public async Task Suspend_Repeated_SuspendsOnce()
    {
        Harness.Panel.AddAccount("acme01");

        var first = await ProvisioningContract.AssertSuspendIsIdempotentAsync(
            Harness.Provider,
            new PanelSuspendContext(ProviderHarness.Server(), ProviderHarness.Service("acme01"), "overdue"),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.True(Harness.Panel.Find("acme01")!.Suspended);
        Assert.Equal(1, Harness.Panel.Count("CMD_API_SELECT_USERS"));
    }

    /// <summary>A repeated unsuspend unsuspends once.</summary>
    [Fact]
    public async Task Unsuspend_Repeated_UnsuspendsOnce()
    {
        Harness.Panel.AddAccount("acme01", suspended: true);

        var first = await ProvisioningContract.AssertUnsuspendIsIdempotentAsync(Harness.Provider, ProviderHarness.Account("acme01"), 3, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.False(Harness.Panel.Find("acme01")!.Suspended);
        Assert.Equal(1, Harness.Panel.Count("CMD_API_SELECT_USERS"));
    }

    /// <summary>A repeated terminate removes the account once and then answers that it is already gone.</summary>
    [Fact]
    public async Task Terminate_Repeated_RemovesOnce()
    {
        Harness.Panel.AddAccount("acme01");

        var first = await ProvisioningContract.AssertTerminateIsIdempotentAsync(
            Harness.Provider,
            new PanelTerminateContext(ProviderHarness.Server(), ProviderHarness.Service("acme01"), "cancelled"),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Null(Harness.Panel.Find("acme01"));
        Assert.Equal(1, Harness.Panel.Count("CMD_API_SELECT_USERS"));
    }

    /// <summary>A repeated package change moves the account once.</summary>
    [Fact]
    public async Task ChangePackage_Repeated_MovesOnce()
    {
        Harness.Panel.AddAccount("acme01", package: "starter");

        var first = await ProvisioningContract.AssertChangePackageIsIdempotentAsync(
            Harness.Provider,
            new PanelChangePackageContext(ProviderHarness.Server(), ProviderHarness.Service("acme01"), new PanelPackage("business")),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal("business", Harness.Panel.Find("acme01")!.Package);
        Assert.Equal(1, Harness.Panel.Count("CMD_API_MODIFY_USER"));
    }

    /// <summary>A repeated password change sets the password each time and succeeds.</summary>
    [Fact]
    public async Task ChangePassword_Repeated_Succeeds()
    {
        Harness.Panel.AddAccount("acme01");

        var first = await ProvisioningContract.AssertChangePasswordIsIdempotentAsync(
            Harness.Provider,
            new PanelChangePasswordContext(ProviderHarness.Server(), ProviderHarness.Service("acme01"), "Fresh-pass-6071"),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal("Fresh-pass-6071", Harness.Panel.Find("acme01")!.Password);
    }

    /// <summary>An account the panel does not hold is a missing account everywhere, and an already terminated one for terminate.</summary>
    [Fact]
    public async Task UnknownAccount_IsNotFoundWithoutThrowing()
    {
        await ProvisioningContract.AssertUnknownAccountIsNotFoundAsync(
            Harness.Provider,
            ProviderHarness.Account("ghost99"),
            new PanelPackage("starter"),
            CancellationToken.None);
    }

    /// <summary>The connection test answers for a reachable panel.</summary>
    [Fact]
    public async Task TestConnection_ReachablePanel_Connects()
    {
        Harness.Panel.AddAccount("acme01");

        var result = await ProvisioningContract.AssertTestConnectionAnswersAsync(
            Harness.Provider,
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
    }

    /// <summary>Following the cursors returns every account exactly once, in pages.</summary>
    [Fact]
    public async Task ListAccounts_FollowingTheCursors_ReturnsEveryAccountOnce()
    {
        for (var index = 0; index < 120; index++)
        {
            Harness.Panel.AddAccount($"user{index:000}");
        }

        var accounts = await ProvisioningContract.AssertListAccountsIsCompleteAsync(Harness.Provider, ProviderHarness.Server(), 5, CancellationToken.None);

        Assert.Equal(120, accounts.Count);
        Assert.Equal(3, Harness.Panel.Count("CMD_API_SHOW_USERS"));
    }
}
