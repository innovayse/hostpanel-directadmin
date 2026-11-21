using System.Text;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Infrastructure;

/// <summary>Building the address and the credentials of a saved server.</summary>
public sealed class DirectAdminEndpointTests
{
    /// <summary>Builds a saved server.</summary>
    /// <param name="hostname">The host name.</param>
    /// <param name="port">The saved port, or <see langword="null"/>.</param>
    /// <param name="useSsl">The saved HTTPS setting.</param>
    /// <param name="username">The saved user.</param>
    /// <param name="token">The saved token.</param>
    /// <returns>The server.</returns>
    private static PanelServerConnection Server(string hostname = "da.example.test", int? port = null, bool useSsl = true, string? username = "reseller", string? token = "key-1234")
    {
        return new PanelServerConnection(1, "one", hostname, null, port, useSsl, username, null, token);
    }

    /// <summary>With no saved port the address uses the DirectAdmin default, and HTTPS follows the saved setting.</summary>
    [Fact]
    public void TryCreate_NoPort_UsesTheDefaultPortOverHttps()
    {
        var endpoint = DirectAdminEndpoint.TryCreate(Server());

        Assert.NotNull(endpoint);
        Assert.Equal("https://da.example.test:2222/", endpoint.BaseAddress.ToString());
    }

    /// <summary>A saved port and a plain HTTP setting are honoured.</summary>
    [Fact]
    public void TryCreate_PortAndPlainHttp_AreHonoured()
    {
        var endpoint = DirectAdminEndpoint.TryCreate(Server(port: 8443, useSsl: false));

        Assert.NotNull(endpoint);
        Assert.Equal("http://da.example.test:8443/", endpoint.BaseAddress.ToString());
    }

    /// <summary>An IPv6 literal is written in brackets, the way the SDK builds the address of a server.</summary>
    [Fact]
    public void TryCreate_Ipv6Host_IsBracketed()
    {
        var endpoint = DirectAdminEndpoint.TryCreate(Server(hostname: "2001:db8::1"));

        Assert.NotNull(endpoint);
        Assert.Equal("https://[2001:db8::1]:2222/", endpoint.BaseAddress.ToString());
    }

    /// <summary>A missing user, a blank token, an unusable host name or a port out of range gives no endpoint.</summary>
    [Fact]
    public void TryCreate_UnusableServer_ReturnsNull()
    {
        Assert.Null(DirectAdminEndpoint.TryCreate(Server(username: null)));
        Assert.Null(DirectAdminEndpoint.TryCreate(Server(token: " ")));
        Assert.Null(DirectAdminEndpoint.TryCreate(Server(hostname: "bad host/name")));
        Assert.Null(DirectAdminEndpoint.TryCreate(Server(hostname: "da.example.test%2e")));
        Assert.Null(DirectAdminEndpoint.TryCreate(Server(hostname: "da.example.test\t")));
        Assert.Null(DirectAdminEndpoint.TryCreate(Server(hostname: "user@da.example.test")));
        Assert.Null(DirectAdminEndpoint.TryCreate(Server(hostname: "da.example.test?x=1")));
        Assert.Null(DirectAdminEndpoint.TryCreate(Server(port: 0)));
        Assert.Null(DirectAdminEndpoint.TryCreate(Server(port: 70000)));
    }

    /// <summary>The header is basic authentication of user and secret, and acting as another user joins the names with a bar.</summary>
    [Fact]
    public void AuthorizationFor_OwnAndActAs_EncodesUserAndSecret()
    {
        var endpoint = DirectAdminEndpoint.TryCreate(Server());

        Assert.NotNull(endpoint);
        Assert.Equal("Basic", endpoint.AuthorizationFor(null).Scheme);
        Assert.Equal("reseller:key-1234", Encoding.UTF8.GetString(Convert.FromBase64String(endpoint.AuthorizationFor(null).Parameter!)));
        Assert.Equal("reseller|acme01:key-1234", Encoding.UTF8.GetString(Convert.FromBase64String(endpoint.AuthorizationFor("acme01").Parameter!)));
    }

    /// <summary>Command arguments are escaped, so a value cannot add an argument of its own.</summary>
    [Fact]
    public void CommandUri_ValueWithSeparators_IsEscaped()
    {
        var endpoint = DirectAdminEndpoint.TryCreate(Server());

        Assert.NotNull(endpoint);
        var uri = endpoint.CommandUri("CMD_API_X", [new KeyValuePair<string, string>("user", "a&b=c")]);

        Assert.Equal("/CMD_API_X", uri.AbsolutePath);
        Assert.Equal("?user=a%26b%3Dc", uri.Query);
    }

    /// <summary>The printed form never contains the secret.</summary>
    [Fact]
    public void ToString_NeverShowsTheSecret()
    {
        var endpoint = DirectAdminEndpoint.TryCreate(Server());

        Assert.NotNull(endpoint);
        Assert.DoesNotContain("key-1234", endpoint.ToString());
    }
}
