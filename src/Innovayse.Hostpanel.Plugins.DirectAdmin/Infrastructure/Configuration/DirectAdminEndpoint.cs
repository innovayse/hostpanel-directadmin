using System.Net.Http.Headers;
using System.Text;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure.Configuration;

/// <summary>
/// Where one DirectAdmin server answers and the credentials the plugin signs its requests with. The user name is a
/// DirectAdmin user (an administrator or a reseller) and the secret is that user's login key or password: both go in
/// the same basic authentication header. The secret never appears in <see cref="ToString"/>.
/// </summary>
public sealed class DirectAdminEndpoint
{
    /// <summary>The separator DirectAdmin reads in a user name to act as another user: <c>reseller|user</c>.</summary>
    private const char ActAsSeparator = '|';

    /// <summary>The scheme of the basic authentication header.</summary>
    private const string BasicScheme = "Basic";

    /// <summary>The credentials' secret, kept private so only the header builder can read it.</summary>
    private readonly string _secret;

    /// <summary>Initializes the endpoint.</summary>
    /// <param name="baseAddress">The address of the panel, ending at its root.</param>
    /// <param name="username">The DirectAdmin user the requests are made as.</param>
    /// <param name="secret">The login key or password of that user.</param>
    private DirectAdminEndpoint(Uri baseAddress, string username, string secret)
    {
        BaseAddress = baseAddress;
        Username = username;
        _secret = secret;
    }

    /// <summary>Gets the address of the panel, ending at its root.</summary>
    public Uri BaseAddress { get; }

    /// <summary>Gets the DirectAdmin user the requests are made as.</summary>
    public string Username { get; }

    /// <summary>Tells whether the server carries the two credentials the plugin signs in with.</summary>
    /// <param name="server">The server the host saved.</param>
    /// <returns><see langword="true"/> when a user name and a login key or password are saved.</returns>
    public static bool HasCredentials(PanelServerConnection server)
    {
        return !string.IsNullOrWhiteSpace(server.Username) && SecretOf(server) is not null;
    }

    /// <summary>
    /// Picks the secret of a server: the API token (a login key, the recommended credential) and, when none is saved, the
    /// password member a host that fills it provides.
    /// </summary>
    /// <param name="server">The server the host saved.</param>
    /// <returns>The secret, or <see langword="null"/> when neither member holds one.</returns>
    private static string? SecretOf(PanelServerConnection server)
    {
        if (!string.IsNullOrWhiteSpace(server.ApiToken))
        {
            return server.ApiToken;
        }

        return string.IsNullOrWhiteSpace(server.Password) ? null : server.Password;
    }

    /// <summary>Builds the endpoint of a server the host saved.</summary>
    /// <param name="server">The server: host name, optional port, the HTTPS setting, the user and the API token (or the password member) that holds the login key or password.</param>
    /// <returns>The endpoint, or <see langword="null"/> when the host name, the port, the user or the token cannot be used.</returns>
    public static DirectAdminEndpoint? TryCreate(PanelServerConnection server)
    {
        var secret = SecretOf(server);
        if (string.IsNullOrWhiteSpace(server.Username) || secret is null)
        {
            return null;
        }

        // The scheme, the port, the IPv6 brackets and the refusal of a host name that is not one all come from the SDK.
        Uri baseAddress;
        try
        {
            baseAddress = PanelServerAddress.BaseUri(server, DirectAdminConnectionDefaults.Port);
        }
        catch (ArgumentException)
        {
            return null;
        }

        return new DirectAdminEndpoint(baseAddress, server.Username, secret);
    }

    /// <summary>Builds the address of a command.</summary>
    /// <param name="command">The command name, such as <c>CMD_API_SHOW_USERS</c>.</param>
    /// <param name="query">The query arguments, already holding every name and value in clear text.</param>
    /// <returns>The absolute address with the arguments escaped.</returns>
    public Uri CommandUri(string command, IEnumerable<KeyValuePair<string, string>> query)
    {
        var text = string.Join(
            "&",
            query.Select(pair => Uri.EscapeDataString(pair.Key) + "=" + Uri.EscapeDataString(pair.Value)));
        return new UriBuilder(BaseAddress) { Path = command, Query = text }.Uri;
    }

    /// <summary>Builds the authorization header of a request.</summary>
    /// <param name="actAs">The DirectAdmin user the request acts as, or <see langword="null"/> to act as the endpoint's own user.</param>
    /// <returns>The basic authentication header; its value is a secret.</returns>
    public AuthenticationHeaderValue AuthorizationFor(string? actAs)
    {
        var user = actAs is null ? Username : Username + ActAsSeparator + actAs;
        var token = Convert.ToBase64String(Encoding.UTF8.GetBytes(user + ":" + _secret));
        return new AuthenticationHeaderValue(BasicScheme, token);
    }

    /// <summary>Describes the endpoint without its secret, so a log line or a failed assertion cannot leak it.</summary>
    /// <returns>The description.</returns>
    public override string ToString()
    {
        return $"DirectAdminEndpoint {{ BaseAddress = {BaseAddress}, Username = {Username}, Secret = *** }}";
    }
}
