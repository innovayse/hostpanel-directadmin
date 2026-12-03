using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Application;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Application;

/// <summary>The connection test: it answers for every kind of server and never throws for a panel it cannot reach.</summary>
public sealed class DirectAdminConnectionTests
{
    /// <summary>Gets the harness the test runs on.</summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>A reachable panel that accepts the credentials is connected, with the number of accounts it holds.</summary>
    [Fact]
    public async Task TestConnectionAsync_ReachablePanel_ConnectsWithTheAccountCount()
    {
        Harness.Panel.AddAccount("acme01");
        Harness.Panel.AddAccount("acme02");

        var result = await Harness.Provider.TestConnectionAsync(new PanelTestConnectionContext(ProviderHarness.Server()), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
        Assert.Equal(2, result.AccountCount);
    }

    /// <summary>A server saved without a secret or without a user has no credentials, and nothing is sent.</summary>
    /// <param name="withSecret">Whether the server carries a secret.</param>
    /// <param name="withUser">Whether the server carries a user.</param>
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task TestConnectionAsync_NoCredential_IsCredentialsMissing(bool withSecret, bool withUser)
    {
        var server = ProviderHarness.Server(
            withSecret ? FakeDirectAdminPanel.ResellerSecret : null,
            withUser ? FakeDirectAdminPanel.ResellerName : null);

        var result = await Harness.Provider.TestConnectionAsync(new PanelTestConnectionContext(server), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.CredentialsMissing, result.Outcome);
        Assert.Empty(Harness.Panel.Requests);
    }

    /// <summary>A server whose address cannot be used is not configured, though it has credentials.</summary>
    [Fact]
    public async Task TestConnectionAsync_UnusableAddress_IsNotConfigured()
    {
        var server = new PanelServerConnection(7, "server-one", "da.example.test/path", null, null, true, FakeDirectAdminPanel.ResellerName, null, FakeDirectAdminPanel.ResellerSecret);

        var result = await Harness.Provider.TestConnectionAsync(new PanelTestConnectionContext(server), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.NotConfigured, result.Outcome);
        Assert.Empty(Harness.Panel.Requests);
    }

    /// <summary>A host that fills the password member and leaves the token empty is served: the password signs in.</summary>
    [Fact]
    public async Task TestConnectionAsync_PasswordMemberOnly_SignsInWithIt()
    {
        var server = new PanelServerConnection(7, "server-one", "da.example.test", null, null, true, FakeDirectAdminPanel.ResellerName, null, null, null, FakeDirectAdminPanel.ResellerSecret);

        var result = await Harness.Provider.TestConnectionAsync(new PanelTestConnectionContext(server), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
    }

    /// <summary>When both the token and the password are saved, the token (the login key) is used.</summary>
    [Fact]
    public async Task TestConnectionAsync_TokenAndPassword_UsesTheToken()
    {
        var server = new PanelServerConnection(7, "server-one", "da.example.test", null, null, true, FakeDirectAdminPanel.ResellerName, null, FakeDirectAdminPanel.ResellerSecret, null, "not-the-key");

        var result = await Harness.Provider.TestConnectionAsync(new PanelTestConnectionContext(server), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
    }

    /// <summary>A panel that rejects the credentials is an authentication failure.</summary>
    [Fact]
    public async Task TestConnectionAsync_WrongCredentials_IsAuthenticationFailed()
    {
        var result = await Harness.Provider.TestConnectionAsync(new PanelTestConnectionContext(ProviderHarness.Server(secret: "wrong-key")), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, result.Outcome);
    }

    /// <summary>A panel that answers a server error, or something that is not its API, is unreachable.</summary>
    /// <param name="status">The status the panel answers.</param>
    /// <param name="body">The body the panel answers.</param>
    [Theory]
    [InlineData(HttpStatusCode.BadGateway, "")]
    [InlineData(HttpStatusCode.OK, "<html>Welcome</html>")]
    public async Task TestConnectionAsync_NotThePanelApi_IsUnreachable(HttpStatusCode status, string body)
    {
        Harness.Panel.ForcedStatus = status;
        Harness.Panel.ForcedBody = body;

        var result = await Harness.Provider.TestConnectionAsync(new PanelTestConnectionContext(ProviderHarness.Server()), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
        Assert.Null(result.Version);
        Assert.Null(result.AccountCount);
    }

    /// <summary>A connection that fails before any answer is unreachable, and the log names the exception type but not its text.</summary>
    [Fact]
    public async Task TestConnectionAsync_ConnectionRefused_IsUnreachableAndLogsOnlyTheType()
    {
        var log = new RecordingLogger<DirectAdminProvisioningProvider>();
        var provider = new DirectAdminProvisioningProvider(
            new ConfigurationBuilder().Build(),
            log,
            new FakePanelTransport(new UnreachablePanel()),
            TimeProvider.System);

        var result = await ProvisioningContract.AssertTestConnectionAnswersAsync(
            provider,
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
        Assert.Contains(log.Lines, line => line.Contains(nameof(DirectAdminApiException), StringComparison.Ordinal));
        Assert.DoesNotContain(log.Lines, line => line.Contains("da.example.test", StringComparison.Ordinal));
    }

    /// <summary>A cancelled call is not a connection failure: the cancellation reaches the host.</summary>
    [Fact]
    public async Task TestConnectionAsync_Cancelled_Throws()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Harness.Provider.TestConnectionAsync(new PanelTestConnectionContext(ProviderHarness.Server()), source.Token));
    }

    /// <summary>A listing refused for lack of permission is an authentication failure.</summary>
    [Fact]
    public async Task TestConnectionAsync_ListingNotPermitted_IsAuthenticationFailed()
    {
        Harness.Panel.RefuseListWith = "You do not have permission to list users";

        var result = await Harness.Provider.TestConnectionAsync(new PanelTestConnectionContext(ProviderHarness.Server()), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, result.Outcome);
    }

    /// <summary>A listing refused for any other reason is not a DirectAdmin answer the plugin understands, so the panel counts as unreachable.</summary>
    [Fact]
    public async Task TestConnectionAsync_ListingRefusedForAnotherReason_IsUnreachable()
    {
        Harness.Panel.RefuseListWith = "The server is busy";

        var result = await Harness.Provider.TestConnectionAsync(new PanelTestConnectionContext(ProviderHarness.Server()), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }
}
