using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Application;

/// <summary>How an operation finds its account: by name, and the list of accounts only to tell a missing account from one that cannot be read.</summary>
public sealed class DirectAdminLookupTests
{
    /// <summary>Gets the harness the test runs on.</summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>An operation on an account that exists never reads the list of accounts, however large the reseller is.</summary>
    [Fact]
    public async Task Operation_OnAnExistingAccount_DoesNotListTheAccounts()
    {
        Harness.Panel.AddAccount("acme01");

        var result = await Harness.Provider.GetUsageAsync(ProviderHarness.Account("acme01"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(0, Harness.Panel.Count("CMD_API_SHOW_USERS"));
        Assert.Equal(0, Harness.Panel.Count("CMD_API_SHOW_RESELLERS"));
        Assert.Equal(1, Harness.Panel.Count("CMD_API_SHOW_USER_CONFIG"));
    }

    /// <summary>A suspend reads the account once and not twice, because the read that finds it is the read that decides.</summary>
    [Fact]
    public async Task Suspend_ReadsTheAccountOnceBeforeTheChange()
    {
        Harness.Panel.AddAccount("acme01");

        await Harness.Provider.SuspendAccountAsync(
            new PanelSuspendContext(ProviderHarness.Server(), ProviderHarness.Service("acme01"), "overdue"),
            CancellationToken.None);

        Assert.Equal(1, Harness.Panel.Count("CMD_API_SHOW_USER_CONFIG"));
        Assert.Equal(1, Harness.Panel.Count("CMD_API_SELECT_USERS"));
    }

    /// <summary>An account the panel neither reads nor lists is not found.</summary>
    [Fact]
    public async Task Operation_OnAMissingAccount_IsNotFound()
    {
        var result = await Harness.Provider.GetUsageAsync(ProviderHarness.Account("ghost01"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>An account that is listed but cannot be read is a refusal, not a missing account.</summary>
    [Fact]
    public async Task Operation_OnAListedAccountThatCannotBeRead_IsRefused()
    {
        Harness.Panel.AddAccount("acme01");
        Harness.Panel.BrokenConfig.Add("acme01");

        var result = await Harness.Provider.GetUsageAsync(ProviderHarness.Account("acme01"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
    }

    /// <summary>When the list cannot be read, a missing account cannot be told from one the user does not own, so the call is refused.</summary>
    [Fact]
    public async Task Operation_OnAnAccountTheListCannotConfirm_IsRefusedWithTheListingReason()
    {
        Harness.Panel.RefuseListWith = "You do not have permission to list users";

        var result = await Harness.Provider.GetUsageAsync(ProviderHarness.Account("ghost01"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>A reseller whose login may not list resellers still finds its users: that refusal reads as an empty list.</summary>
    [Fact]
    public async Task Create_WhenTheResellerListIsRefused_StillWorksForUsers()
    {
        Harness.Panel.RefuseResellerListWith = "You do not have permission to list resellers";

        var result = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
    }
}
