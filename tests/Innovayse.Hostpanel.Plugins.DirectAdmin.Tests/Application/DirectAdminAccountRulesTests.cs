using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Application;

/// <summary>The panel's fixed rules for an account name and a domain, answered without a request.</summary>
public sealed class DirectAdminAccountRulesTests
{
    /// <summary>Gets the harness the test runs on.</summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>A name and a domain that follow the rules are accepted, for a new and for an existing account.</summary>
    /// <param name="use">What the names are for.</param>
    [Theory]
    [InlineData(PanelAccountNameUse.NewAccount)]
    [InlineData(PanelAccountNameUse.ExistingAccount)]
    public async Task CheckAccountNamesAsync_ValidNames_AreAccepted(PanelAccountNameUse use)
    {
        var check = await Harness.Provider.CheckAccountNamesAsync(new PanelAccountNamesContext("acme01", "example.test", use), CancellationToken.None);

        Assert.Equal(PanelAccountNamesCheck.Accepted, check);
        Assert.Empty(Harness.Panel.Requests);
    }

    /// <summary>A refused name does not refuse the domain, and the other way round.</summary>
    [Fact]
    public async Task CheckAccountNamesAsync_OneBadName_RefusesOnlyThatName()
    {
        var badUser = await Harness.Provider.CheckAccountNamesAsync(new PanelAccountNamesContext("1Acme", "example.test", PanelAccountNameUse.NewAccount), CancellationToken.None);
        var badDomain = await Harness.Provider.CheckAccountNamesAsync(new PanelAccountNamesContext("acme01", "no_dot", PanelAccountNameUse.NewAccount), CancellationToken.None);

        Assert.Equal(new PanelAccountNamesCheck(false, true), badUser);
        Assert.Equal(new PanelAccountNamesCheck(true, false), badDomain);
    }

    /// <summary>A name that was not given is not checked and reads accepted.</summary>
    [Fact]
    public async Task CheckAccountNamesAsync_NamesNotGiven_AreAccepted()
    {
        var check = await Harness.Provider.CheckAccountNamesAsync(new PanelAccountNamesContext(null, null, PanelAccountNameUse.NewAccount), CancellationToken.None);

        Assert.Equal(PanelAccountNamesCheck.Accepted, check);
    }

    /// <summary>A name the check accepts is never refused for its form by the create, so the two use one rule.</summary>
    [Fact]
    public async Task CheckAccountNamesAsync_AcceptedNames_AreNotRefusedByTheCreateForTheirForm()
    {
        var check = await Harness.Provider.CheckAccountNamesAsync(new PanelAccountNamesContext("acme01", "example.test", PanelAccountNameUse.NewAccount), CancellationToken.None);
        var created = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.True(check.UsernameAccepted && check.DomainAccepted);
        Assert.Equal(PanelOperationOutcome.Succeeded, created.Outcome);
    }
}
