using System.Net;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Application;

/// <summary>No credential, password or sign in link reaches a result, a context's printed form or a log line.</summary>
public sealed class DirectAdminSecretsTests
{
    /// <summary>The new password of the password change; synthetic.</summary>
    private const string NewPassword = "Fresh-pass-6071";

    /// <summary>Gets the harness the test runs on.</summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>After a create, a password change, a link and a failing call, the log holds none of the secrets.</summary>
    [Fact]
    public async Task Operations_NeverLogASecret()
    {
        var secrets = new[] { FakeDirectAdminPanel.ResellerSecret, ProviderHarness.SamplePassword, NewPassword, FakeDirectAdminPanel.OneTimeKey, FakeDirectAdminPanel.LoginUrl };

        await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);
        await Harness.Provider.ChangePasswordAsync(
            new PanelChangePasswordContext(ProviderHarness.Server(), ProviderHarness.Service("acme01"), NewPassword),
            CancellationToken.None);
        await Harness.Provider.CreateSsoLinkAsync(
            new PanelSsoContext(ProviderHarness.Server(), ProviderHarness.Service("acme01"), null),
            CancellationToken.None);
        await Harness.Provider.SuspendAccountAsync(
            new PanelSuspendContext(ProviderHarness.Server(secret: "wrong-key"), ProviderHarness.Service("acme01"), "overdue"),
            CancellationToken.None);
        Harness.Panel.ForcedStatus = HttpStatusCode.InternalServerError;
        await Assert.ThrowsAnyAsync<Exception>(() => Harness.Provider.CreateAccountAsync(ProviderHarness.Create(username: "acme02"), CancellationToken.None));

        Assert.NotEmpty(Harness.Log.Lines);
        foreach (var line in Harness.Log.Lines)
        {
            foreach (var secret in secrets)
            {
                Assert.DoesNotContain(secret, line, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>The results the host receives print without the link or the account's password.</summary>
    [Fact]
    public async Task Results_PrintWithoutSecrets()
    {
        var created = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);
        var link = await Harness.Provider.CreateSsoLinkAsync(
            new PanelSsoContext(ProviderHarness.Server(), ProviderHarness.Service("acme01"), null),
            CancellationToken.None);

        ProvisioningContract.AssertHidesSecrets(created, ProviderHarness.SamplePassword, FakeDirectAdminPanel.ResellerSecret);
        ProvisioningContract.AssertHidesSecrets(link, FakeDirectAdminPanel.LoginUrl, FakeDirectAdminPanel.OneTimeKey);
        ProvisioningContract.AssertHidesSecrets(ProviderHarness.Create(), ProviderHarness.SamplePassword, FakeDirectAdminPanel.ResellerSecret);
    }
}
