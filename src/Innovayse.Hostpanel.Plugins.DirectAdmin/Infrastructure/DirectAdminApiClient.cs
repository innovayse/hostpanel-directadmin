using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure;

/// <summary>
/// Calls one DirectAdmin server's <c>CMD_API_*</c> commands over the client the host's transport provides, with
/// <c>json=yes</c> so every answer is JSON. Reads use GET; every change uses POST with a form body, so no password ever
/// sits in an address. It logs the command and the HTTP status and nothing the panel said.
/// </summary>
internal sealed class DirectAdminApiClient : IDirectAdminApi
{
    /// <summary>The number of random bytes behind the name and the secret of a one time sign in key.</summary>
    private const int KeyBytes = 24;

    /// <summary>The prefix of the name of a one time sign in key, so an administrator can tell the plugin's keys apart.</summary>
    private const string KeyNamePrefix = "hp-sso-";

    /// <summary>The media type the plugin asks the panel to answer in.</summary>
    private const string JsonMediaType = "application/json";

    /// <summary>The client from the host's transport; the host owns its connection pool.</summary>
    private readonly HttpClient _http;

    /// <summary>Where the server answers and the credentials the requests are signed with.</summary>
    private readonly DirectAdminEndpoint _endpoint;

    /// <summary>Structured logger; it never receives a credential, a name or a panel sentence.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes the client.</summary>
    /// <param name="http">The client created by the host's transport for this operation.</param>
    /// <param name="endpoint">Where the server answers and the credentials to sign with.</param>
    /// <param name="logger">Structured logger.</param>
    public DirectAdminApiClient(HttpClient http, DirectAdminEndpoint endpoint, ILogger logger)
    {
        _http = http;
        _endpoint = endpoint;
        _logger = logger;
    }

    /// <inheritdoc/>
    public string ControlPanelUrl => _endpoint.BaseAddress.ToString();

    /// <inheritdoc/>
    public async Task<bool> CheckLoginAsync(CancellationToken ct)
    {
        var sent = await SendAsync(HttpMethod.Get, DirectAdminCommands.LoginTest, [], null, ct);
        return sent.Refusal is null && !sent.Value.Failed;
    }

    /// <inheritdoc/>
    public async Task<DirectAdminResult<IReadOnlyList<string>>> ListUsersAsync(CancellationToken ct)
    {
        var sent = await SendAsync(HttpMethod.Get, DirectAdminCommands.ShowUsers, [], null, ct);
        return Map(sent, reply => reply.List);
    }

    /// <inheritdoc/>
    public async Task<DirectAdminResult<IReadOnlyList<string>>> ListPackagesAsync(CancellationToken ct)
    {
        var sent = await SendAsync(HttpMethod.Get, DirectAdminCommands.ShowPackages, [], null, ct);
        return Map(sent, reply => reply.List);
    }

    /// <inheritdoc/>
    public async Task<DirectAdminResult<DirectAdminUser>> GetUserAsync(string username, CancellationToken ct)
    {
        var sent = await SendAsync(HttpMethod.Get, DirectAdminCommands.ShowUserConfig, [Pair(DirectAdminFields.User, username)], null, ct);
        return Map(
            sent,
            reply => new DirectAdminUser(
                username,
                reply.Field(DirectAdminFields.Domain),
                reply.Field(DirectAdminFields.Package),
                reply.Field(DirectAdminFields.Suspended) == DirectAdminFields.Yes,
                DirectAdminMegabytes.ToBytes(reply.Field(DirectAdminFields.Quota)),
                DirectAdminMegabytes.ToBytes(reply.Field(DirectAdminFields.Bandwidth))));
    }

    /// <inheritdoc/>
    public async Task<DirectAdminResult<DirectAdminUsage>> GetUsageAsync(string username, CancellationToken ct)
    {
        var sent = await SendAsync(HttpMethod.Get, DirectAdminCommands.ShowUserUsage, [Pair(DirectAdminFields.User, username)], null, ct);
        return Map(
            sent,
            reply => new DirectAdminUsage(
                DirectAdminMegabytes.ToBytes(reply.Field(DirectAdminFields.Quota)),
                DirectAdminMegabytes.ToBytes(reply.Field(DirectAdminFields.Bandwidth))));
    }

    /// <inheritdoc/>
    public async Task<DirectAdminResult> CreateUserAsync(DirectAdminNewUser user, CancellationToken ct)
    {
        var sent = await SendAsync(
            HttpMethod.Post,
            DirectAdminCommands.AccountUser,
            [
                Pair(DirectAdminFields.Action, DirectAdminFields.ActionCreate),
                Pair(DirectAdminFields.Add, DirectAdminFields.AddSubmit),
                Pair(DirectAdminFields.Username, user.Username),
                Pair(DirectAdminFields.Email, user.Email),
                Pair(DirectAdminFields.Password, user.Password),
                Pair(DirectAdminFields.PasswordConfirmation, user.Password),
                Pair(DirectAdminFields.Domain, user.Domain),
                Pair(DirectAdminFields.Package, user.PackageName),
                Pair(DirectAdminFields.Ip, DirectAdminFields.IpAssign),
                Pair(DirectAdminFields.Notify, DirectAdminFields.No),
            ],
            null,
            ct);
        return ToCommandResult(sent);
    }

    /// <inheritdoc/>
    public async Task<DirectAdminResult> SetSuspendedAsync(string username, bool suspended, CancellationToken ct)
    {
        var sent = await SendAsync(
            HttpMethod.Post,
            DirectAdminCommands.SelectUsers,
            [
                Pair(DirectAdminFields.Location, DirectAdminFields.LocationSelectUsers),
                Pair(DirectAdminFields.Suspend, suspended ? DirectAdminFields.SuspendValue : DirectAdminFields.UnsuspendValue),
                Pair(DirectAdminFields.Select0, username),
            ],
            null,
            ct);
        return ToCommandResult(sent);
    }

    /// <inheritdoc/>
    public async Task<DirectAdminResult> DeleteUserAsync(string username, CancellationToken ct)
    {
        var sent = await SendAsync(
            HttpMethod.Post,
            DirectAdminCommands.SelectUsers,
            [
                Pair(DirectAdminFields.Confirmed, DirectAdminFields.ConfirmedValue),
                Pair(DirectAdminFields.Delete, DirectAdminFields.Yes),
                Pair(DirectAdminFields.Select0, username),
            ],
            null,
            ct);
        return ToCommandResult(sent);
    }

    /// <inheritdoc/>
    public async Task<DirectAdminResult> ChangePackageAsync(string username, string packageName, CancellationToken ct)
    {
        var sent = await SendAsync(
            HttpMethod.Post,
            DirectAdminCommands.ModifyUser,
            [
                Pair(DirectAdminFields.Action, DirectAdminFields.ActionPackage),
                Pair(DirectAdminFields.User, username),
                Pair(DirectAdminFields.Package, packageName),
            ],
            null,
            ct);
        return ToCommandResult(sent);
    }

    /// <inheritdoc/>
    public async Task<DirectAdminResult> ChangePasswordAsync(string username, string password, CancellationToken ct)
    {
        var sent = await SendAsync(
            HttpMethod.Post,
            DirectAdminCommands.UserPassword,
            [
                Pair(DirectAdminFields.Username, username),
                Pair(DirectAdminFields.Password, password),
                Pair(DirectAdminFields.PasswordConfirmation, password),
            ],
            null,
            ct);
        return ToCommandResult(sent);
    }

    /// <inheritdoc/>
    /// <exception cref="DirectAdminApiException">The panel accepted the key but gave no usable sign in address.</exception>
    public async Task<DirectAdminResult<string>> CreateLoginUrlAsync(string username, CancellationToken ct)
    {
        // The key is created as the account itself (reseller|user), so the address signs in to that account only.
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(KeyBytes)).ToLowerInvariant();
        var name = KeyNamePrefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(KeyBytes / 2)).ToLowerInvariant();
        var sent = await SendAsync(
            HttpMethod.Post,
            DirectAdminCommands.LoginKeys,
            [
                Pair(DirectAdminFields.Action, DirectAdminFields.ActionCreate),
                Pair(DirectAdminFields.KeyType, DirectAdminFields.KeyTypeOneTimeUrl),
                Pair(DirectAdminFields.KeyName, name),
                Pair(DirectAdminFields.Key, secret),
                Pair(DirectAdminFields.KeyConfirmation, secret),
                Pair(DirectAdminFields.Expiry, DirectAdminFields.ExpiryFiveMinutes),
                Pair(DirectAdminFields.RedirectUrl, DirectAdminFields.RedirectRoot),
            ],
            username,
            ct);

        if (sent.Refusal is { } denied)
        {
            return DirectAdminResult<string>.Refuse(denied);
        }

        if (sent.Value.Failed)
        {
            return DirectAdminResult<string>.Refuse(DirectAdminRefusals.Classify(sent.Value.PanelText));
        }

        var url = sent.Value.Field(DirectAdminFields.Url);
        var usable = Uri.TryCreate(url, UriKind.Absolute, out var address)
            && (address.Scheme == Uri.UriSchemeHttps || address.Scheme == Uri.UriSchemeHttp);
        if (!usable || url is null)
        {
            throw new DirectAdminApiException(DirectAdminCommands.LoginKeys, (int)HttpStatusCode.OK, "the answer holds no usable sign in address");
        }

        return DirectAdminResult<string>.Ok(url);
    }

    /// <summary>Builds one argument.</summary>
    /// <param name="name">The argument name.</param>
    /// <param name="value">The argument value in clear text.</param>
    /// <returns>The pair.</returns>
    private static KeyValuePair<string, string> Pair(string name, string value)
    {
        return new KeyValuePair<string, string>(name, value);
    }

    /// <summary>Turns an answer into the result of a command that returns nothing.</summary>
    /// <param name="sent">The answer, or the refusal of the credentials.</param>
    /// <returns>Accepted when the panel did not report an error, otherwise the classified refusal.</returns>
    private static DirectAdminResult ToCommandResult(DirectAdminResult<DirectAdminReplyWire> sent)
    {
        if (sent.Refusal is { } denied)
        {
            return DirectAdminResult.Refuse(denied);
        }

        return sent.Value.Failed
            ? DirectAdminResult.Refuse(DirectAdminRefusals.Classify(sent.Value.PanelText))
            : DirectAdminResult.Accept();
    }

    /// <summary>Turns an answer into the result of a command that returns a value.</summary>
    /// <typeparam name="T">The kind of value.</typeparam>
    /// <param name="sent">The answer, or the refusal of the credentials.</param>
    /// <param name="read">Reads the value from an answer that carries no error.</param>
    /// <returns>The value, or the classified refusal.</returns>
    private static DirectAdminResult<T> Map<T>(DirectAdminResult<DirectAdminReplyWire> sent, Func<DirectAdminReplyWire, T> read)
        where T : class
    {
        if (sent.Refusal is { } denied)
        {
            return DirectAdminResult<T>.Refuse(denied);
        }

        return sent.Value.Failed
            ? DirectAdminResult<T>.Refuse(DirectAdminRefusals.Classify(sent.Value.PanelText))
            : DirectAdminResult<T>.Ok(read(sent.Value));
    }

    /// <summary>Sends one command and reads its answer.</summary>
    /// <param name="method">GET for a read, POST for a change.</param>
    /// <param name="command">The command name.</param>
    /// <param name="arguments">The arguments: in the address for a GET, in the form body for a POST.</param>
    /// <param name="actAs">The user the request acts as, or <see langword="null"/> for the endpoint's own user.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The flattened answer, or an access refusal when the panel rejected the credentials (HTTP 401 or 403).</returns>
    /// <exception cref="DirectAdminApiException">The panel answered a server error, or something that is not its JSON.</exception>
    private async Task<DirectAdminResult<DirectAdminReplyWire>> SendAsync(
        HttpMethod method,
        string command,
        IReadOnlyList<KeyValuePair<string, string>> arguments,
        string? actAs,
        CancellationToken ct)
    {
        var query = new List<KeyValuePair<string, string>> { Pair(DirectAdminFields.Json, DirectAdminFields.Yes) };
        if (method == HttpMethod.Get)
        {
            query.AddRange(arguments);
        }

        using var request = new HttpRequestMessage(method, _endpoint.CommandUri(command, query));
        request.Headers.Authorization = _endpoint.AuthorizationFor(actAs);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        if (method == HttpMethod.Post)
        {
            request.Content = new FormUrlEncodedContent(arguments);
        }

        using var response = await _http.SendAsync(request, ct);
        var status = (int)response.StatusCode;
        if (status is 401 or 403)
        {
            _logger.LogWarning("DirectAdmin {Command} was not allowed (HTTP {Status}).", command, status);
            return DirectAdminResult<DirectAdminReplyWire>.Refuse(PanelRefusalReason.AccessDenied);
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new DirectAdminApiException(command, status, "unexpected status");
        }

        var body = await response.Content.ReadAsStringAsync(ct);
        return DirectAdminResult<DirectAdminReplyWire>.Ok(DirectAdminReplyReader.Read(command, status, body));
    }
}
