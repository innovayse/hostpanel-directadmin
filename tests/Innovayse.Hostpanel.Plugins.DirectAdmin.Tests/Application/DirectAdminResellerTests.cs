using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Application;

/// <summary>Reseller accounts: created with the reseller command, listed from the reseller list, and never confused with users.</summary>
public sealed class DirectAdminResellerTests
{
    /// <summary>Gets the harness the test runs on.</summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>A create at the reseller level and a call to the reseller operation both use the reseller command.</summary>
    /// <param name="viaLevel"><see langword="true"/> to ask through the level of the ordinary create.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreateReseller_UsesTheResellerCommand(bool viaLevel)
    {
        var context = ProviderHarness.Create();
        var result = viaLevel
            ? await Harness.Provider.CreateAccountAsync(context with { Level = PanelAccountLevel.Reseller }, CancellationToken.None)
            : await Harness.Provider.CreateResellerAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("acme01", result.ProvisioningRef);
        Assert.True(Harness.Panel.Find("acme01")!.IsReseller);
        Assert.Equal(1, Harness.Panel.Count("CMD_API_ACCOUNT_RESELLER"));
        Assert.Equal(0, Harness.Panel.Count("CMD_API_ACCOUNT_USER"));
    }

    /// <summary>A repeat of a reseller create answers AlreadyApplied and creates nothing.</summary>
    [Fact]
    public async Task CreateReseller_Repeated_IsAlreadyApplied()
    {
        await Harness.Provider.CreateResellerAsync(ProviderHarness.Create(), CancellationToken.None);

        var again = await Harness.Provider.CreateResellerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, again.Outcome);
        Assert.Equal(1, Harness.Panel.Count("CMD_API_ACCOUNT_RESELLER"));
    }

    /// <summary>A user name held by an ordinary account is refused for a reseller create, and the account stays an ordinary one.</summary>
    [Fact]
    public async Task CreateReseller_NameHeldByAUser_IsRefusedAndLeavesTheUser()
    {
        Harness.Panel.AddAccount("acme01");

        var result = await Harness.Provider.CreateResellerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.False(Harness.Panel.Find("acme01")!.IsReseller);
        Assert.Equal(0, Harness.Panel.Count("CMD_API_ACCOUNT_RESELLER"));
    }

    /// <summary>A user name held by a reseller is refused for a user create.</summary>
    [Fact]
    public async Task CreateAccount_NameHeldByAReseller_IsRefused()
    {
        Harness.Panel.AddAccount("acme01", reseller: true);

        var result = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
    }

    /// <summary>A reseller create without a client address is refused before any request, like a user create.</summary>
    [Fact]
    public async Task CreateReseller_NoEmail_IsRefusedWithoutARequest()
    {
        var result = await Harness.Provider.CreateResellerAsync(ProviderHarness.Create(email: null), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Empty(Harness.Panel.Requests);
    }

    /// <summary>The reseller listing and a listing at the reseller level return the resellers only.</summary>
    [Fact]
    public async Task ListResellers_ReturnsTheResellersOnly()
    {
        Harness.Panel.AddAccount("shop01", reseller: true);
        Harness.Panel.AddAccount("acme01");

        var direct = await Harness.Provider.ListResellersAsync(new PanelListAccountsContext(ProviderHarness.Server(), null), CancellationToken.None);
        var byLevel = await Harness.Provider.ListAccountsAsync(
            new PanelListAccountsContext(ProviderHarness.Server(), null) { Level = PanelAccountLevel.Reseller },
            CancellationToken.None);

        Assert.Equal(new[] { "shop01" }, direct.Accounts.Select(account => account.ProvisioningRef).ToArray());
        Assert.Equal(new[] { "shop01" }, byLevel.Accounts.Select(account => account.ProvisioningRef).ToArray());
    }

    /// <summary>The reseller listing follows its cursors to the end and returns every reseller once.</summary>
    [Fact]
    public async Task ListResellers_FollowingTheCursors_ReturnsEveryResellerOnce()
    {
        for (var index = 0; index < 60; index++)
        {
            Harness.Panel.AddAccount($"shop{index:000}", reseller: true);
        }

        var accounts = new List<string>();
        string? cursor = null;
        do
        {
            var page = await Harness.Provider.ListResellersAsync(new PanelListAccountsContext(ProviderHarness.Server(), cursor), CancellationToken.None);
            accounts.AddRange(page.Accounts.Select(account => account.ProvisioningRef));
            cursor = page.NextCursor;
        }
        while (cursor is not null);

        Assert.Equal(60, accounts.Distinct().Count());
    }

    /// <summary>A refused reseller listing refuses the call.</summary>
    [Fact]
    public async Task ListResellers_WrongCredentials_IsRefused()
    {
        var result = await Harness.Provider.ListResellersAsync(new PanelListAccountsContext(ProviderHarness.Server(secret: "wrong-key"), null), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>A reseller account is read, suspended and found by its reference like any account.</summary>
    [Fact]
    public async Task OperationsOnAReseller_FindTheAccountByItsReference()
    {
        Harness.Panel.AddAccount("shop01", reseller: true);

        var result = await Harness.Provider.SuspendAccountAsync(new PanelSuspendContext(ProviderHarness.Server(), ProviderHarness.Service("shop01"), "overdue"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.True(Harness.Panel.Find("shop01")!.Suspended);
    }

    /// <summary>A listing for the user level lists the users and no reseller.</summary>
    [Fact]
    public async Task ListAccountsAsync_UserLevel_ListsTheUsersOnly()
    {
        Harness.Panel.AddAccount("acme01");
        Harness.Panel.AddAccount("shop01", reseller: true);

        var result = await Harness.Provider.ListAccountsAsync(
            new PanelListAccountsContext(ProviderHarness.Server(), null) { Level = PanelAccountLevel.User },
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("acme01", Assert.Single(result.Accounts).ProvisioningRef);
    }

    /// <summary>A create for the user level, or with no level, creates a user with the user command.</summary>
    /// <param name="level">The level, or <see langword="null"/> for an ordinary account.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(PanelAccountLevel.User)]
    public async Task CreateAccountAsync_UserLevel_CreatesTheAccount(PanelAccountLevel? level)
    {
        var context = ProviderHarness.Create() with { Level = level };

        var result = await Harness.Provider.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.False(Harness.Panel.Find("acme01")!.IsReseller);
    }
}
