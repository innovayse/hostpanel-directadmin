using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Application;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;

/// <summary>
/// The provider wired the way the host wires it, with the real classes and only the outside faked: a fake panel behind a
/// fake transport, a recording logger and a stopped clock. It also builds the contexts the tests send.
/// </summary>
internal sealed class ProviderHarness
{
    /// <summary>The moment the stopped clock shows.</summary>
    public static readonly DateTimeOffset Now = new(2026, 11, 11, 9, 30, 0, TimeSpan.Zero);

    /// <summary>The password every sample create uses; synthetic.</summary>
    public const string SamplePassword = "Sample-pass-9154";

    /// <summary>Initializes the harness with an empty panel that offers the packages <c>starter</c> and <c>business</c>.</summary>
    public ProviderHarness()
    {
        Panel = new FakeDirectAdminPanel();
        Transport = new FakePanelTransport(Panel);
        Log = new RecordingLogger<DirectAdminProvisioningProvider>();
        Provider = new DirectAdminProvisioningProvider(
            new ConfigurationBuilder().Build(),
            Log,
            Transport,
            new ManualTimeProvider(Now));
    }

    /// <summary>Gets the fake panel.</summary>
    public FakeDirectAdminPanel Panel { get; }

    /// <summary>Gets the fake transport.</summary>
    public FakePanelTransport Transport { get; }

    /// <summary>Gets the logger the provider writes to.</summary>
    public RecordingLogger<DirectAdminProvisioningProvider> Log { get; }

    /// <summary>Gets the provider under test.</summary>
    public DirectAdminProvisioningProvider Provider { get; }

    /// <summary>Builds the saved server of the fake panel, reached over HTTPS on the default port.</summary>
    /// <param name="secret">The login key to use; the fake accepts <see cref="FakeDirectAdminPanel.ResellerSecret"/>.</param>
    /// <param name="username">The user to use; the fake accepts <see cref="FakeDirectAdminPanel.ResellerName"/>.</param>
    /// <returns>The server.</returns>
    public static PanelServerConnection Server(string? secret = FakeDirectAdminPanel.ResellerSecret, string? username = FakeDirectAdminPanel.ResellerName)
    {
        return new PanelServerConnection(7, "server-one", "da.example.test", "192.0.2.10", null, true, username, null, secret);
    }

    /// <summary>Builds the reference of a service.</summary>
    /// <param name="username">The account's user name, or <see langword="null"/> for a create.</param>
    /// <returns>The service.</returns>
    public static PanelService Service(string? username)
    {
        return new PanelService(42, username);
    }

    /// <summary>Builds the context of an operation on one account.</summary>
    /// <param name="username">The account's user name.</param>
    /// <returns>The context.</returns>
    public static PanelAccountContext Account(string username)
    {
        return new PanelAccountContext(Server(), Service(username));
    }

    /// <summary>Builds a create for the sample client.</summary>
    /// <param name="username">The user name the host chose.</param>
    /// <param name="package">The package name.</param>
    /// <param name="email">The client's e-mail address, or <see langword="null"/> when the host has none.</param>
    /// <param name="domain">The primary domain of the account.</param>
    /// <returns>The context.</returns>
    public static PanelCreateAccountContext Create(string username = "acme01", string package = "starter", string? email = "owner@example.test", string domain = "example.test")
    {
        return new PanelCreateAccountContext(
            Server(),
            Service(null),
            new PanelClientRef("client-1", email, "Sample Client"),
            new PanelPackage(package),
            domain,
            username,
            SamplePassword);
    }
}
