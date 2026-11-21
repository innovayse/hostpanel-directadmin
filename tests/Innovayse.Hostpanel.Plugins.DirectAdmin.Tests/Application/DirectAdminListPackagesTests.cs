using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Application;

/// <summary>Listing the packages of a panel with their limits.</summary>
public sealed class DirectAdminListPackagesTests
{
    /// <summary>Gets the harness the test runs on.</summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>Every package is listed with its limits in bytes and counts, unlimited as no limit, and no inode limit.</summary>
    [Fact]
    public async Task ListPackagesAsync_ReportsEveryPackageWithItsLimits()
    {
        Harness.Panel.PackageLimits["business"] = new FakePackage { Quota = "2048", Bandwidth = "10240", Emails = "unlimited", Databases = "5", Domains = "unlimited" };

        var result = await Harness.Provider.ListPackagesAsync(new PanelListPackagesContext(ProviderHarness.Server()), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.NotNull(result.Value);
        Assert.Equal(2, result.Value.Count);
        var starter = result.Value[0];
        Assert.Equal("starter", starter.Name);
        Assert.Equal(524_288_000L, starter.DiskLimitBytes);
        Assert.Null(starter.BandwidthLimitBytes);
        Assert.Equal(25, starter.MailboxesLimit);
        Assert.Null(starter.DatabasesLimit);
        Assert.Equal(10, starter.DomainsLimit);
        Assert.Null(starter.InodesLimit);
        var business = result.Value[1];
        Assert.Equal("business", business.Name);
        Assert.Equal(2_147_483_648L, business.DiskLimitBytes);
        Assert.Equal(10_737_418_240L, business.BandwidthLimitBytes);
        Assert.Null(business.MailboxesLimit);
        Assert.Equal(5, business.DatabasesLimit);
        Assert.Null(business.DomainsLimit);
        Assert.Equal(2, Harness.Panel.Requests.Count(request => request.Query.ContainsKey("package")));
    }

    /// <summary>A reseller with no packages gets an empty list, not a refusal.</summary>
    [Fact]
    public async Task ListPackagesAsync_NoPackages_IsAnEmptyList()
    {
        Harness.Panel.Packages.Clear();

        var result = await Harness.Provider.ListPackagesAsync(new PanelListPackagesContext(ProviderHarness.Server()), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.NotNull(result.Value);
        Assert.Empty(result.Value);
    }

    /// <summary>A panel that refuses to read one package refuses the whole listing, so no package is hidden.</summary>
    [Fact]
    public async Task ListPackagesAsync_RefusedPackageRead_RefusesTheListing()
    {
        Harness.Panel.RefusePackageReadWith = "You do not have permission to do that";

        var result = await Harness.Provider.ListPackagesAsync(new PanelListPackagesContext(ProviderHarness.Server()), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Null(result.Value);
    }

    /// <summary>A server whose credentials the panel rejects is refused for access.</summary>
    [Fact]
    public async Task ListPackagesAsync_WrongSecret_IsAnAccessRefusal()
    {
        var result = await Harness.Provider.ListPackagesAsync(new PanelListPackagesContext(ProviderHarness.Server("wrong-secret")), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>The listing passes the well formed checks of the SDK: names are not empty and unique, no limit is negative.</summary>
    [Fact]
    public async Task ListPackagesAsync_FollowsTheContract()
    {
        var packages = await ProvisioningContract.AssertPackagesAreWellFormedAsync(Harness.Provider, ProviderHarness.Server(), CancellationToken.None);

        Assert.Equal(2, packages.Count);
    }
}
