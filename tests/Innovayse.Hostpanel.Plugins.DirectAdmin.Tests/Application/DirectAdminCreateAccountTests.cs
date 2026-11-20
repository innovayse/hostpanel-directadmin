using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Application;

/// <summary>Creating an account: what is sent, what is refused before the panel is asked, and how a lost answer is recovered.</summary>
public sealed class DirectAdminCreateAccountTests
{
    /// <summary>Gets the harness the test runs on.</summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>A create sends the account to the panel and answers the user name as the reference, with the panel's login page.</summary>
    [Fact]
    public async Task CreateAccountAsync_NewAccount_IsCreatedOnThePanel()
    {
        var result = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("acme01", result.ProvisioningRef);
        Assert.Equal("https://da.example.test:2222/", result.ControlPanelUrl);
        var account = Harness.Panel.Find("acme01");
        Assert.NotNull(account);
        Assert.Equal("example.test", account.Domain);
        Assert.Equal("starter", account.Package);
        Assert.Equal(ProviderHarness.SamplePassword, account.Password);
        Assert.Equal(1, Harness.Transport.ClientsCreated);
    }

    /// <summary>The client's e-mail address becomes the account's contact address.</summary>
    [Fact]
    public async Task CreateAccountAsync_ClientWithEmail_UsesTheEmail()
    {
        await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);

        var create = Harness.Panel.Requests.Single(request => request.Command == "CMD_API_ACCOUNT_USER");
        Assert.Equal("owner@example.test", create.Form["email"]);
    }

    /// <summary>A client without an e-mail address is refused before any request, and no address is invented.</summary>
    /// <param name="email">The client's address.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateAccountAsync_ClientWithoutEmail_IsRefusedWithoutARequest(string? email)
    {
        var result = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(email: email), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Panel.Requests);
        Assert.Equal(0, Harness.Transport.ClientsCreated);
    }

    /// <summary>A user name DirectAdmin cannot accept is refused without a request.</summary>
    [Fact]
    public async Task CreateAccountAsync_InvalidUsername_IsRefusedWithoutAskingThePanel()
    {
        var result = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(username: "Bad-Name"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.UsernameInvalid, result.Reason);
        Assert.Empty(Harness.Panel.Requests);
    }

    /// <summary>A package the panel does not offer is refused before the create is sent.</summary>
    [Fact]
    public async Task CreateAccountAsync_UnknownPackage_IsRefusedBeforeTheCreate()
    {
        var result = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(package: "gold"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Equal(0, Harness.Panel.Count("CMD_API_ACCOUNT_USER"));
    }

    /// <summary>A user name the panel already holds is the host's own earlier attempt: it is not created again and its domain is reported.</summary>
    [Fact]
    public async Task CreateAccountAsync_ExistingUsername_AnswersAlreadyAppliedWithTheDomain()
    {
        Harness.Panel.AddAccount("acme01", "old.example.test");

        var result = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal("acme01", result.ProvisioningRef);
        Assert.Equal("old.example.test", result.ExistingDomain);
        Assert.Equal(0, Harness.Panel.Count("CMD_API_ACCOUNT_USER"));
    }

    /// <summary>A refusal is classified into a reason and the panel's sentence is not returned.</summary>
    [Fact]
    public async Task CreateAccountAsync_PanelRefuses_AnswersTheClassifiedReason()
    {
        Harness.Panel.RefuseCreateWith = "The reseller limit was reached";

        var result = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.LimitReached, result.Reason);
        Assert.Null(result.ProvisioningRef);
    }

    /// <summary>When the create was applied but its answer was an error, the account is found and answered as already there.</summary>
    [Fact]
    public async Task CreateAccountAsync_AppliedButAnsweredAnError_AnswersAlreadyApplied()
    {
        Harness.Panel.CreateAppliesButFails = true;

        var result = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal("acme01", result.ProvisioningRef);
    }

    /// <summary>A server saved without a token cannot be called: the create is refused as access denied, with no request.</summary>
    [Fact]
    public async Task CreateAccountAsync_ServerWithoutToken_IsRefusedWithoutAskingThePanel()
    {
        var context = ProviderHarness.Create() with { Server = ProviderHarness.Server(secret: null) };

        var result = await Harness.Provider.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(Harness.Panel.Requests);
        Assert.Equal(0, Harness.Transport.ClientsCreated);
    }

    /// <summary>A panel that rejects the credentials is a refusal of access, not an exception.</summary>
    [Fact]
    public async Task CreateAccountAsync_WrongCredentials_IsRefusedAsAccessDenied()
    {
        var context = ProviderHarness.Create() with { Server = ProviderHarness.Server(secret: "wrong-key") };

        var result = await Harness.Provider.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>A server error leaves the outcome unknown, so the create throws and the host retries.</summary>
    [Fact]
    public async Task CreateAccountAsync_ServerError_Throws()
    {
        Harness.Panel.ForcedStatus = HttpStatusCode.BadGateway;

        await Assert.ThrowsAsync<DirectAdminApiException>(() => Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None));
    }

    /// <summary>A domain DirectAdmin cannot host is refused without a request.</summary>
    [Fact]
    public async Task CreateAccountAsync_InvalidDomain_IsRefusedWithoutAskingThePanel()
    {
        var result = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(domain: "not a domain"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.DomainInvalid, result.Reason);
        Assert.Empty(Harness.Panel.Requests);
    }

    /// <summary>A marker word inside the caller's own domain does not change the reason the panel gave.</summary>
    [Fact]
    public async Task CreateAccountAsync_MarkerWordInTheDomain_DoesNotChangeTheReason()
    {
        Harness.Panel.RefuseCreateWith = "Domain limit-hosting.test is not valid";

        var result = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(domain: "limit-hosting.test"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.DomainInvalid, result.Reason);
    }
}
