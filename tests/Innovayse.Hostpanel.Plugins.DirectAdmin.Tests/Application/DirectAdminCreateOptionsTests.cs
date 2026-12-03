using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Application;

/// <summary>The address a new account is given: the panel's pick by default, or the address a product option names.</summary>
public sealed class DirectAdminCreateOptionsTests
{
    /// <summary>Gets the harness the test runs on.</summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>Without an option, and with the option set to <c>assign</c>, the panel picks the address.</summary>
    /// <param name="option">The option value, or <see langword="null"/> for no option.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("assign")]
    [InlineData(" ASSIGN ")]
    public async Task CreateAccountAsync_NoAddressOption_LetsThePanelPick(string? option)
    {
        var options = option is null ? null : new Dictionary<string, string> { ["ip"] = option };

        await Harness.Provider.CreateAccountAsync(ProviderHarness.Create() with { ProductOptions = options }, CancellationToken.None);

        var request = Harness.Panel.Requests.Single(item => item.Command == "CMD_API_ACCOUNT_USER");
        Assert.Equal("assign", request.Form["ip"]);
    }

    /// <summary>An address option is sent to the panel in its canonical form.</summary>
    /// <param name="option">What the product says.</param>
    /// <param name="sent">What the panel is sent.</param>
    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData(" 203.0.113.7 ", "203.0.113.7")]
    [InlineData("2001:DB8::1", "2001:db8::1")]
    public async Task CreateAccountAsync_AddressOption_IsSent(string option, string sent)
    {
        var context = ProviderHarness.Create() with { ProductOptions = new Dictionary<string, string> { ["ip"] = option } };

        var result = await Harness.Provider.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(sent, Harness.Panel.Find("acme01")!.Ip);
    }

    /// <summary>An address option that is not an address is refused before any request, never replaced by the panel's pick.</summary>
    /// <param name="option">What the product says.</param>
    [Theory]
    [InlineData("shared")]
    [InlineData("203.0.113")]
    [InlineData("1")]
    [InlineData("203.0.113.7; drop")]
    public async Task CreateAccountAsync_BadAddressOption_IsRefusedWithoutARequest(string option)
    {
        var context = ProviderHarness.Create() with { ProductOptions = new Dictionary<string, string> { ["ip"] = option } };

        var result = await Harness.Provider.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Panel.Requests);
    }

    /// <summary>A reseller is always given the panel's pick: the address option is for users.</summary>
    [Fact]
    public async Task CreateResellerAsync_AddressOption_IsNotSent()
    {
        var context = ProviderHarness.Create() with { ProductOptions = new Dictionary<string, string> { ["ip"] = "203.0.113.7" } };

        await Harness.Provider.CreateResellerAsync(context, CancellationToken.None);

        var request = Harness.Panel.Requests.Single(item => item.Command == "CMD_API_ACCOUNT_RESELLER");
        Assert.Equal("assign", request.Form["ip"]);
    }
}
