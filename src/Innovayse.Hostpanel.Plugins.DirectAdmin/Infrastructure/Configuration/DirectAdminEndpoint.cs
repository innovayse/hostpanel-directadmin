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

    /// <summary>The scheme of an address on a server whose saved setting is HTTPS.</summary>
    private const string SecureScheme = "https";

    /// <summary>The scheme of an address on a server whose saved setting is plain HTTP.</summary>
    private const string PlainScheme = "http";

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

    /// <summary>Builds the endpoint of a server the host saved.</summary>
    /// <param name="server">The server: host name, optional port, the HTTPS setting, the user and the API token that holds the login key or password.</param>
    /// <returns>The endpoint, or <see langword="null"/> when the host name, the port, the user or the token cannot be used.</returns>
    public static DirectAdminEndpoint? TryCreate(PanelServerConnection server)
    {
        if (string.IsNullOrWhiteSpace(server.Username) || string.IsNullOrWhiteSpace(server.ApiToken))
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(server.Hostname) || Uri.CheckHostName(server.Hostname) == UriHostNameType.Unknown)
        {
            return null;
        }

        var port = server.Port ?? DirectAdminConnectionDefaults.Port;
        if (port is < DirectAdminConnectionDefaults.MinPort or > DirectAdminConnectionDefaults.MaxPort)
        {
            return null;
        }

        var scheme = server.UseSsl ? SecureScheme : PlainScheme;
        var baseAddress = new UriBuilder(scheme, server.Hostname, port).Uri;
        return new DirectAdminEndpoint(baseAddress, server.Username, server.ApiToken);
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
