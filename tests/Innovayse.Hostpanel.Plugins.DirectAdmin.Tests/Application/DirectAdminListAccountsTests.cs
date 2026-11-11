using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Application;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Application;

/// <summary>Listing the accounts of a panel for reconciliation.</summary>
public sealed class DirectAdminListAccountsTests
{
    /// <summary>Gets the harness the test runs on.</summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>The first page holds the accounts in name order with their domain, package, status and login page, and a cursor for the next page.</summary>
    [Fact]
    public async Task ListAccountsAsync_FirstPage_ReportsTheAccountsAndACursor()
    {
        for (var index = 0; index < DirectAdminProvisioningProvider.AccountsPerPage + 5; index++)
        {
            Harness.Panel.AddAccount($"user{index:000}", $"site{index}.example.test", "business", suspended: index == 1);
        }

        var page = await Harness.Provider.ListAccountsAsync(new PanelListAccountsContext(ProviderHarness.Server(), null), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, page.Outcome);
        Assert.Equal(DirectAdminProvisioningProvider.AccountsPerPage, page.Accounts.Count);
        Assert.Equal("user000", page.Accounts[0].ProvisioningRef);
        Assert.Equal("site0.example.test", page.Accounts[0].Domain);
        Assert.Equal("business", page.Accounts[0].PackageName);
        Assert.Equal(PanelAccountStatus.Active, page.Accounts[0].Status);
        Assert.Equal(PanelAccountStatus.Suspended, page.Accounts[1].Status);
        Assert.Equal("https://da.example.test:2222/", page.Accounts[0].ControlPanelUrl);
        Assert.Equal("user049", page.NextCursor);
    }

    /// <summary>The last page has the rest and no cursor.</summary>
    [Fact]
    public async Task ListAccountsAsync_LastPage_HasNoCursor()
    {
        for (var index = 0; index < DirectAdminProvisioningProvider.AccountsPerPage + 5; index++)
        {
            Harness.Panel.AddAccount($"user{index:000}");
        }

        var page = await Harness.Provider.ListAccountsAsync(new PanelListAccountsContext(ProviderHarness.Server(), "user049"), CancellationToken.None);

        Assert.Equal(5, page.Accounts.Count);
        Assert.Null(page.NextCursor);
    }

    /// <summary>A panel with no accounts lists an empty page.</summary>
    [Fact]
    public async Task ListAccountsAsync_NoAccounts_IsAnEmptyPage()
    {
        var page = await Harness.Provider.ListAccountsAsync(new PanelListAccountsContext(ProviderHarness.Server(), null), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, page.Outcome);
        Assert.Empty(page.Accounts);
        Assert.Null(page.NextCursor);
    }

    /// <summary>A panel that rejects the credentials refuses the listing as access denied.</summary>
    [Fact]
    public async Task ListAccountsAsync_WrongCredentials_IsRefused()
    {
        var page = await Harness.Provider.ListAccountsAsync(new PanelListAccountsContext(ProviderHarness.Server(secret: "wrong-key"), null), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, page.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, page.Reason);
    }

    /// <summary>An account removed between the listing and the read of its configuration is left out, not a failure of the listing.</summary>
    [Fact]
    public async Task ListAccountsAsync_AccountVanishesDuringTheRead_IsSkipped()
    {
        Harness.Panel.AddAccount("user001");
        Harness.Panel.AddAccount("user002");
        Harness.Panel.AddAccount("user003");
        Harness.Panel.VanishWhenRead.Add("user002");

        var page = await Harness.Provider.ListAccountsAsync(new PanelListAccountsContext(ProviderHarness.Server(), null), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, page.Outcome);
        Assert.Equal(new[] { "user001", "user003" }, page.Accounts.Select(account => account.ProvisioningRef).ToArray());
    }

    /// <summary>An account that is still listed but cannot be read refuses the page.</summary>
    [Fact]
    public async Task ListAccountsAsync_ListedAccountCannotBeRead_IsRefused()
    {
        Harness.Panel.AddAccount("user001");
        Harness.Panel.BrokenConfig.Add("user001");

        var page = await Harness.Provider.ListAccountsAsync(new PanelListAccountsContext(ProviderHarness.Server(), null), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, page.Outcome);
        Assert.Equal(PanelRefusalReason.Other, page.Reason);
    }
}
