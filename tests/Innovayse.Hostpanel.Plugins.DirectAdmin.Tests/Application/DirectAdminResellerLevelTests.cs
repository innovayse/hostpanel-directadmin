using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Application;

/// <summary>The plugin serves user accounts only: a reseller level is refused and never served as a user.</summary>
public sealed class DirectAdminResellerLevelTests
{
    /// <summary>Gets the harness the test runs on.</summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>A reseller create is refused before any request and creates no user in its place.</summary>
    [Fact]
    public async Task CreateAccountAsync_ResellerLevel_IsRefusedWithoutARequest()
    {
        var context = ProviderHarness.Create() with { Level = PanelAccountLevel.Reseller };

        var result = await Harness.Provider.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Panel.Requests);
        Assert.Null(Harness.Panel.Find("acme01"));
    }

    /// <summary>A create for the user level, or with no level, creates the account as before.</summary>
    /// <param name="level">The level, or <see langword="null"/> for an ordinary account.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(PanelAccountLevel.User)]
    public async Task CreateAccountAsync_UserLevel_CreatesTheAccount(PanelAccountLevel? level)
    {
        var context = ProviderHarness.Create() with { Level = level };

        var result = await Harness.Provider.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.NotNull(Harness.Panel.Find("acme01"));
    }

    /// <summary>A listing of resellers is refused and never answers the users in their place.</summary>
    [Fact]
    public async Task ListAccountsAsync_ResellerLevel_IsRefusedWithoutARequest()
    {
        Harness.Panel.AddAccount("acme01");

        var result = await Harness.Provider.ListAccountsAsync(
            new PanelListAccountsContext(ProviderHarness.Server(), null) { Level = PanelAccountLevel.Reseller },
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Panel.Requests);
    }

    /// <summary>A listing for the user level lists the users.</summary>
    [Fact]
    public async Task ListAccountsAsync_UserLevel_ListsTheUsers()
    {
        Harness.Panel.AddAccount("acme01");

        var result = await Harness.Provider.ListAccountsAsync(
            new PanelListAccountsContext(ProviderHarness.Server(), null) { Level = PanelAccountLevel.User },
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Single(result.Accounts);
    }
}
