using System.Net;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Application;

/// <summary>What happens when the outcome is unknown: the operations throw so the host retries, a cancellation passes through, and no secret is in what is thrown.</summary>
public sealed class DirectAdminFailureTests
{
    /// <summary>Gets the harness the test runs on.</summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>Builds every operation that acts on an existing account, each as a call the test can run.</summary>
    /// <param name="ct">The token every call is given.</param>
    /// <returns>The operations by name.</returns>
    private (string Name, Func<Task> Call)[] AccountOperations(CancellationToken ct)
    {
        var server = ProviderHarness.Server();
        var service = ProviderHarness.Service("acme01");
        return
        [
            ("suspend", () => Harness.Provider.SuspendAccountAsync(new PanelSuspendContext(server, service, "overdue"), ct)),
            ("unsuspend", () => Harness.Provider.UnsuspendAccountAsync(new PanelAccountContext(server, service), ct)),
            ("terminate", () => Harness.Provider.TerminateAccountAsync(new PanelTerminateContext(server, service, "cancelled"), ct)),
            ("change package", () => Harness.Provider.ChangePackageAsync(new PanelChangePackageContext(server, service, new PanelPackage("business")), ct)),
            ("change password", () => Harness.Provider.ChangePasswordAsync(new PanelChangePasswordContext(server, service, "Fresh-pass-6071"), ct)),
            ("single sign on", () => Harness.Provider.CreateSsoLinkAsync(new PanelSsoContext(server, service, null), ct)),
            ("usage", () => Harness.Provider.GetUsageAsync(new PanelAccountContext(server, service), ct)),
            ("list accounts", () => Harness.Provider.ListAccountsAsync(new PanelListAccountsContext(server, null), ct)),
        ];
    }

    /// <summary>A server error leaves the outcome unknown for every operation: each throws instead of answering.</summary>
    [Fact]
    public async Task EveryOperation_ServerError_Throws()
    {
        Harness.Panel.AddAccount("acme01");
        Harness.Panel.ForcedStatus = HttpStatusCode.BadGateway;

        foreach (var (_, call) in AccountOperations(CancellationToken.None))
        {
            await Assert.ThrowsAsync<DirectAdminApiException>(call);
        }
    }

    /// <summary>A cancelled call passes the cancellation on for every operation, instead of turning it into an answer.</summary>
    [Fact]
    public async Task EveryOperation_Cancelled_PropagatesTheCancellation()
    {
        Harness.Panel.AddAccount("acme01");
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        foreach (var (_, call) in AccountOperations(source.Token))
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(call);
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), source.Token));
    }

    /// <summary>What is thrown for a server error or for a page that is not the API holds no credential, password, account name or address.</summary>
    /// <param name="status">The status the panel answers.</param>
    /// <param name="body">The body the panel answers.</param>
    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "trace with acme01 and Sample-pass-9154")]
    [InlineData(HttpStatusCode.OK, "<html>reseller-login-key-4821 acme01</html>")]
    public async Task Exceptions_NeverCarrySecretsOrNames(HttpStatusCode status, string body)
    {
        Harness.Panel.ForcedStatus = status;
        Harness.Panel.ForcedBody = body;

        var failure = await Assert.ThrowsAsync<DirectAdminApiException>(
            () => Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None));

        foreach (var forbidden in new[] { FakeDirectAdminPanel.ResellerSecret, ProviderHarness.SamplePassword, "acme01", "da.example.test", "reseller" })
        {
            Assert.DoesNotContain(forbidden, failure.Message, StringComparison.Ordinal);
        }
    }
}
