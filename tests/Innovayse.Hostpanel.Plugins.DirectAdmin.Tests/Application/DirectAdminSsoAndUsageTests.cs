using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Application;

/// <summary>The one time sign in link and the usage figures.</summary>
public sealed class DirectAdminSsoAndUsageTests
{
    /// <summary>Gets the harness the test runs on.</summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>The link is created as the account itself and handed to the host; it prints masked.</summary>
    [Fact]
    public async Task CreateSsoLinkAsync_ExistingAccount_IssuesTheLink()
    {
        Harness.Panel.AddAccount("acme01");

        var result = await Harness.Provider.CreateSsoLinkAsync(
            new PanelSsoContext(ProviderHarness.Server(), ProviderHarness.Service("acme01"), "203.0.113.5"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(FakeDirectAdminPanel.LoginUrl, result.Url);
        var key = Harness.Panel.Requests.Single(request => request.Command == "CMD_API_LOGIN_KEYS");
        Assert.StartsWith(FakeDirectAdminPanel.ResellerName + "|acme01:", key.Credentials, StringComparison.Ordinal);
        Assert.DoesNotContain(FakeDirectAdminPanel.OneTimeKey, result.ToString(), StringComparison.Ordinal);
        Assert.Equal("one_time_url", key.Form["type"]);
        Assert.Equal("5m", key.Form["expiry"]);
    }

    /// <summary>Every call asks the panel for a new link.</summary>
    [Fact]
    public async Task CreateSsoLinkAsync_CalledTwice_AsksForTwoKeys()
    {
        Harness.Panel.AddAccount("acme01");
        var context = new PanelSsoContext(ProviderHarness.Server(), ProviderHarness.Service("acme01"), null);

        await Harness.Provider.CreateSsoLinkAsync(context, CancellationToken.None);
        await Harness.Provider.CreateSsoLinkAsync(context, CancellationToken.None);

        Assert.Equal(2, Harness.Panel.Count("CMD_API_LOGIN_KEYS"));
    }

    /// <summary>A link for an account the panel does not hold is a missing account and asks for no key.</summary>
    [Fact]
    public async Task CreateSsoLinkAsync_UnknownAccount_IsNotFound()
    {
        var result = await Harness.Provider.CreateSsoLinkAsync(
            new PanelSsoContext(ProviderHarness.Server(), ProviderHarness.Service("ghost99"), null),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Equal(0, Harness.Panel.Count("CMD_API_LOGIN_KEYS"));
    }

    /// <summary>Usage combines what is used with the quotas, in bytes, and stamps the moment it was read.</summary>
    [Fact]
    public async Task GetUsageAsync_ExistingAccount_ReportsBytes()
    {
        Harness.Panel.AddAccount("acme01");

        var result = await Harness.Provider.GetUsageAsync(ProviderHarness.Account("acme01"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.NotNull(result.Usage);
        Assert.Equal(13_107_200L, result.Usage.DiskUsedBytes);
        Assert.Equal(524_288_000L, result.Usage.DiskLimitBytes);
        Assert.Equal(3_145_728L, result.Usage.BandwidthUsedBytes);
        Assert.Null(result.Usage.BandwidthLimitBytes);
        Assert.Equal(ProviderHarness.Now, result.Usage.ReadAt);
    }

    /// <summary>Usage carries the mailbox, database and domain figures, unlimited as no limit, and no inode figure.</summary>
    [Fact]
    public async Task GetUsageAsync_ExistingAccount_ReportsTheCounts()
    {
        Harness.Panel.AddAccount("acme01");

        var result = await Harness.Provider.GetUsageAsync(ProviderHarness.Account("acme01"), CancellationToken.None);

        Assert.NotNull(result.Usage);
        Assert.Equal(3, result.Usage.MailboxesUsed);
        Assert.Equal(25, result.Usage.MailboxesLimit);
        Assert.Equal(1, result.Usage.DatabasesUsed);
        Assert.Null(result.Usage.DatabasesLimit);
        Assert.Equal(2, result.Usage.DomainsUsed);
        Assert.Equal(10, result.Usage.DomainsLimit);
        Assert.Null(result.Usage.InodesUsed);
        Assert.Null(result.Usage.InodesLimit);
    }

    /// <summary>Usage of an account the panel does not hold is a missing account.</summary>
    [Fact]
    public async Task GetUsageAsync_UnknownAccount_IsNotFound()
    {
        var result = await Harness.Provider.GetUsageAsync(ProviderHarness.Account("ghost99"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }
}
