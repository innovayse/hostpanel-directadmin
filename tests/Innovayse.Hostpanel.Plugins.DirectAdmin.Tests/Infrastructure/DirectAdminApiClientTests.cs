using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Infrastructure;

/// <summary>The API client against the fake panel: what it sends, how it reads the answers and what a failure reveals.</summary>
public sealed class DirectAdminApiClientTests
{
    /// <summary>The fake panel the client talks to.</summary>
    private readonly FakeDirectAdminPanel _panel = new();

    /// <summary>Builds a client for the fake panel.</summary>
    /// <param name="secret">The login key to sign in with.</param>
    /// <param name="handler">The handler the client talks to, or <see langword="null"/> for the fake panel.</param>
    /// <returns>The client.</returns>
    private DirectAdminApiClient Client(
        string secret = FakeDirectAdminPanel.ResellerSecret,
        HttpMessageHandler? handler = null)
    {
        var endpoint = DirectAdminEndpoint.TryCreate(ProviderHarness.Server(secret));
        Assert.NotNull(endpoint);
        return new DirectAdminApiClient(
            new HttpClient(handler ?? _panel, disposeHandler: false),
            endpoint,
            new PluginHttp(TimeProvider.System),
            NullLogger.Instance);
    }

    /// <summary>A read is a GET to the panel's own address with json=yes and the credentials in the header only.</summary>
    [Fact]
    public async Task ListUsersAsync_SendsAnAuthenticatedJsonGet()
    {
        _panel.AddAccount("acme01");

        var users = await Client().ListUsersAsync(CancellationToken.None);

        var request = Assert.Single(_panel.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https", request.Scheme);
        Assert.Equal("da.example.test", request.Host);
        Assert.Equal(2222, request.Port);
        Assert.Equal("CMD_API_SHOW_USERS", request.Command);
        Assert.Equal("yes", request.Query["json"]);
        Assert.Equal(FakeDirectAdminPanel.ResellerName + ":" + FakeDirectAdminPanel.ResellerSecret, request.Credentials);
        Assert.Equal(new[] { "acme01" }, users.Value);
    }

    /// <summary>A change is a POST whose arguments, the password included, travel in the body and never in the address.</summary>
    [Fact]
    public async Task CreateUserAsync_SendsAPostWithTheSecretsInTheBodyOnly()
    {
        var created = await Client().CreateUserAsync(
            new DirectAdminNewUser("acme01", ProviderHarness.SamplePassword, "owner@example.test", "example.test", "starter"),
            CancellationToken.None);

        var request = Assert.Single(_panel.Requests);
        Assert.Null(created.Refusal);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("CMD_API_ACCOUNT_USER", request.Command);
        Assert.Equal(new[] { "json" }, request.Query.Keys);
        Assert.Equal("create", request.Form["action"]);
        Assert.Equal(ProviderHarness.SamplePassword, request.Form["passwd"]);
        Assert.Equal(ProviderHarness.SamplePassword, request.Form["passwd2"]);
        Assert.Equal("assign", request.Form["ip"]);
        Assert.Equal("no", request.Form["notify"]);
    }

    /// <summary>The configuration is read into the account with its quotas in bytes and unlimited as no limit.</summary>
    [Fact]
    public async Task GetUserAsync_ReadsTheConfiguration()
    {
        _panel.AddAccount("acme01", "shop.example.test", "business", suspended: true);

        var user = await Client().GetUserAsync("acme01", CancellationToken.None);

        var limits = new DirectAdminFigures(524_288_000L, null, 25, null, 10);
        Assert.Equal(new DirectAdminUser("shop.example.test", "business", true, "192.0.2.20", limits), user.Value);
    }

    /// <summary>The usage is read into the same figures, as the amounts in use.</summary>
    [Fact]
    public async Task GetUsageAsync_ReadsWhatIsUsed()
    {
        _panel.AddAccount("acme01");

        var usage = await Client().GetUsageAsync("acme01", CancellationToken.None);

        Assert.Equal(new DirectAdminFigures(13_107_200L, 3_145_728L, 3, 1, 2), usage.Value);
    }

    /// <summary>One package is asked for with a GET that names it, and its limits are read into the figures.</summary>
    [Fact]
    public async Task GetPackageAsync_ReadsTheLimitsOfThePackage()
    {
        _panel.PackageLimits["business"] = new FakePackage { Quota = "2048", Bandwidth = "10240", Emails = "unlimited", Databases = "5", Domains = "unlimited" };

        var package = await Client().GetPackageAsync("business", CancellationToken.None);

        var request = Assert.Single(_panel.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("CMD_API_PACKAGES_USER", request.Command);
        Assert.Equal("business", request.Query["package"]);
        Assert.Equal(new DirectAdminFigures(2_147_483_648L, 10_737_418_240L, null, 5, null), package.Value);
    }

    /// <summary>A panel that rejects the credentials is a refusal of access, not an exception.</summary>
    [Fact]
    public async Task ListUsersAsync_WrongSecret_IsAnAccessRefusal()
    {
        var users = await Client("wrong-secret").ListUsersAsync(CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, users.Refusal);
    }

    /// <summary>A server error leaves the outcome unknown: it throws, and the message holds neither the body nor the secret.</summary>
    [Fact]
    public async Task ListUsersAsync_ServerError_ThrowsWithoutTheBody()
    {
        _panel.ForcedStatus = HttpStatusCode.InternalServerError;
        _panel.ForcedBody = "stack trace with db-password-5521";

        var failure = await Assert.ThrowsAsync<DirectAdminApiException>(() => Client().ListUsersAsync(CancellationToken.None));

        Assert.Contains("HTTP 500", failure.Message);
        Assert.DoesNotContain("db-password-5521", failure.Message);
        Assert.DoesNotContain(FakeDirectAdminPanel.ResellerSecret, failure.Message);
    }

    /// <summary>An answer larger than the limit is not read: the call throws and names no panel text.</summary>
    [Fact]
    public async Task ListUsersAsync_AnswerOverTheLimit_Throws()
    {
        _panel.ForcedBody = new string('a', (8 * 1024 * 1024) + 1);

        var failure = await Assert.ThrowsAsync<DirectAdminApiException>(
            () => Client().ListUsersAsync(CancellationToken.None));

        Assert.Contains("larger than the limit", failure.Message);
    }

    /// <summary>A refused connection throws one exception whose message holds no address and no secret.</summary>
    [Fact]
    public async Task ListUsersAsync_ConnectionRefused_ThrowsWithoutTheAddress()
    {
        var failure = await Assert.ThrowsAsync<DirectAdminApiException>(
            () => Client(handler: new UnreachablePanel()).ListUsersAsync(CancellationToken.None));

        Assert.Contains("refused or dropped", failure.Message);
        Assert.DoesNotContain("da.example.test", failure.Message);
        Assert.DoesNotContain(FakeDirectAdminPanel.ResellerSecret, failure.Message);
    }

    /// <summary>An answer that is not the panel's JSON, such as a login page, throws instead of being read.</summary>
    [Fact]
    public async Task ListUsersAsync_HtmlPage_Throws()
    {
        _panel.ForcedBody = "<html>login</html>";

        await Assert.ThrowsAsync<DirectAdminApiException>(() => Client().ListUsersAsync(CancellationToken.None));
    }

    /// <summary>The sign in key is created as the account itself and its address is returned.</summary>
    [Fact]
    public async Task CreateLoginUrlAsync_ActsAsTheAccount()
    {
        _panel.AddAccount("acme01");

        var link = await Client().CreateLoginUrlAsync("acme01", null, CancellationToken.None);

        var request = Assert.Single(_panel.Requests);
        Assert.Equal(FakeDirectAdminPanel.ResellerName + "|acme01:" + FakeDirectAdminPanel.ResellerSecret, request.Credentials);
        Assert.Equal("one_time_url", request.Form["type"]);
        Assert.Equal(FakeDirectAdminPanel.LoginUrl, link.Value);
    }

    /// <summary>An accepted key without a usable address is a refusal for another reason, and the address is never invented.</summary>
    [Fact]
    public async Task CreateLoginUrlAsync_NoAddressInTheAnswer_RefusesAsOther()
    {
        _panel.AddAccount("acme01");
        _panel.ForcedBody = """{"error":"0","text":"Key created"}""";

        var link = await Client().CreateLoginUrlAsync("acme01", null, CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, link.Refusal);
    }
}
