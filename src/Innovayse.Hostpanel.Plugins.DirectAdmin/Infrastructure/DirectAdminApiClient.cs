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
    /// <summary>The number of random bytes behind the secret of a one time sign in key.</summary>
    private const int KeyBytes = 24;

    /// <summary>The number of random bytes behind the name of a one time sign in key.</summary>
    private const int KeyNameBytes = 12;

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
        var sent = await SendAsync(new DirectAdminCall(HttpMethod.Get, DirectAdminCommands.LoginTest, [], []), ct);
        return sent.Refusal is null && !sent.Value.Failed;
    }

    /// <inheritdoc/>
    public Task<DirectAdminResult<IReadOnlyList<string>>> ListUsersAsync(CancellationToken ct)
    {
        return QueryAsync(new DirectAdminCall(HttpMethod.Get, DirectAdminCommands.ShowUsers, [], []), reply => reply.List, ct);
    }

    /// <inheritdoc/>
    public Task<DirectAdminResult<IReadOnlyList<string>>> ListPackagesAsync(CancellationToken ct)
    {
        return QueryAsync(new DirectAdminCall(HttpMethod.Get, DirectAdminCommands.ShowPackages, [], []), reply => reply.List, ct);
    }

    /// <inheritdoc/>
    public Task<DirectAdminResult<DirectAdminUser>> GetUserAsync(string username, CancellationToken ct)
    {
        var request = new DirectAdminCall(
            HttpMethod.Get,
            DirectAdminCommands.ShowUserConfig,
            [Pair(DirectAdminFields.User, username)],
            [username]);
        return QueryAsync(
            request,
            reply => new DirectAdminUser(
                reply.Field(DirectAdminFields.Domain),
                reply.Field(DirectAdminFields.Package),
                reply.Field(DirectAdminFields.Suspended) == DirectAdminFields.Yes,
                DirectAdminMegabytes.ToBytes(reply.Field(DirectAdminFields.Quota)),
                DirectAdminMegabytes.ToBytes(reply.Field(DirectAdminFields.Bandwidth))),
            ct);
    }

    /// <inheritdoc/>
    public Task<DirectAdminResult<DirectAdminUsage>> GetUsageAsync(string username, CancellationToken ct)
    {
        var request = new DirectAdminCall(
            HttpMethod.Get,
            DirectAdminCommands.ShowUserUsage,
            [Pair(DirectAdminFields.User, username)],
            [username]);
        return QueryAsync(
            request,
            reply => new DirectAdminUsage(
                DirectAdminMegabytes.ToBytes(reply.Field(DirectAdminFields.Quota)),
                DirectAdminMegabytes.ToBytes(reply.Field(DirectAdminFields.Bandwidth))),
            ct);
    }

    /// <inheritdoc/>
    public Task<DirectAdminResult> CreateUserAsync(DirectAdminNewUser user, CancellationToken ct)
    {
        return CommandAsync(
            new DirectAdminCall(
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
                [user.Username, user.Email, user.Password, user.Domain, user.PackageName]),
            ct);
    }

    /// <inheritdoc/>
    public Task<DirectAdminResult> SetSuspendedAsync(string username, bool suspended, CancellationToken ct)
    {
        return CommandAsync(
            new DirectAdminCall(
                HttpMethod.Post,
                DirectAdminCommands.SelectUsers,
                [
                    Pair(DirectAdminFields.Location, DirectAdminFields.LocationSelectUsers),
                    Pair(DirectAdminFields.Suspend, suspended ? DirectAdminFields.SuspendValue : DirectAdminFields.UnsuspendValue),
                    Pair(DirectAdminFields.Select0, username),
                ],
                [username]),
            ct);
    }

    /// <inheritdoc/>
    public Task<DirectAdminResult> DeleteUserAsync(string username, CancellationToken ct)
    {
        return CommandAsync(
            new DirectAdminCall(
                HttpMethod.Post,
                DirectAdminCommands.SelectUsers,
                [
                    Pair(DirectAdminFields.Confirmed, DirectAdminFields.ConfirmedValue),
                    Pair(DirectAdminFields.Delete, DirectAdminFields.Yes),
                    Pair(DirectAdminFields.Select0, username),
                ],
                [username]),
            ct);
    }

    /// <inheritdoc/>
    public Task<DirectAdminResult> ChangePackageAsync(string username, string packageName, CancellationToken ct)
    {
        return CommandAsync(
            new DirectAdminCall(
                HttpMethod.Post,
                DirectAdminCommands.ModifyUser,
                [
                    Pair(DirectAdminFields.Action, DirectAdminFields.ActionPackage),
                    Pair(DirectAdminFields.User, username),
                    Pair(DirectAdminFields.Package, packageName),
                ],
                [username, packageName]),
            ct);
    }

    /// <inheritdoc/>
    public Task<DirectAdminResult> ChangePasswordAsync(string username, string password, CancellationToken ct)
    {
        return CommandAsync(
            new DirectAdminCall(
                HttpMethod.Post,
                DirectAdminCommands.UserPassword,
                [
                    Pair(DirectAdminFields.Username, username),
                    Pair(DirectAdminFields.Password, password),
                    Pair(DirectAdminFields.PasswordConfirmation, password),
                ],
                [username, password]),
            ct);
    }

    /// <inheritdoc/>
    /// <exception cref="DirectAdminApiException">The panel accepted the key but gave no usable sign in address.</exception>
    public Task<DirectAdminResult<string>> CreateLoginUrlAsync(string username, CancellationToken ct)
    {
        // The key is created as the account itself (reseller|user), so the address signs in to that account only.
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(KeyBytes)).ToLowerInvariant();
        var name = KeyNamePrefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(KeyNameBytes)).ToLowerInvariant();
        var request = new DirectAdminCall(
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
            [username, name, secret],
            username);
        return QueryAsync(request, ReadLoginUrl, ct);
    }

    /// <summary>Builds one argument.</summary>
    /// <param name="name">The argument name.</param>
    /// <param name="value">The argument value in clear text.</param>
    /// <returns>The pair.</returns>
    private static KeyValuePair<string, string> Pair(string name, string value)
    {
        return new KeyValuePair<string, string>(name, value);
    }

    /// <summary>Reads the sign in address out of the answer to the key command.</summary>
    /// <param name="reply">The answer, which carries no error.</param>
    /// <returns>The absolute http or https address.</returns>
    /// <exception cref="DirectAdminApiException">The answer holds no usable address.</exception>
    private static string ReadLoginUrl(DirectAdminReplyWire reply)
    {
        var url = reply.Field(DirectAdminFields.Url);
        var usable = Uri.TryCreate(url, UriKind.Absolute, out var address)
            && (address.Scheme == Uri.UriSchemeHttps || address.Scheme == Uri.UriSchemeHttp);
        if (!usable || url is null)
        {
            throw new DirectAdminApiException(DirectAdminCommands.LoginKeys, (int)HttpStatusCode.OK, "the answer holds no usable sign in address");
        }

        return url;
    }

    /// <summary>Sends a command that returns nothing and turns the answer into accepted or a classified refusal.</summary>
    /// <param name="request">The command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the reason the panel refused.</returns>
    private async Task<DirectAdminResult> CommandAsync(DirectAdminCall request, CancellationToken ct)
    {
        var sent = await SendAsync(request, ct);
        if (sent.Refusal is { } denied)
        {
            return DirectAdminResult.Refuse(denied);
        }

        return sent.Value.Failed ? DirectAdminResult.Refuse(Classify(sent.Value, request)) : DirectAdminResult.Accept();
    }

    /// <summary>Sends a command that returns a value and turns the answer into that value or a classified refusal.</summary>
    /// <typeparam name="T">The kind of value.</typeparam>
    /// <param name="request">The command.</param>
    /// <param name="read">Reads the value from an answer that carries no error.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The value, or the reason the panel refused.</returns>
    private async Task<DirectAdminResult<T>> QueryAsync<T>(DirectAdminCall request, Func<DirectAdminReplyWire, T> read, CancellationToken ct)
        where T : class
    {
        var sent = await SendAsync(request, ct);
        if (sent.Refusal is { } denied)
        {
            return DirectAdminResult<T>.Refuse(denied);
        }

        return sent.Value.Failed ? DirectAdminResult<T>.Refuse(Classify(sent.Value, request)) : DirectAdminResult<T>.Ok(read(sent.Value));
    }

    /// <summary>Picks the refusal reason for an answer that carries an error.</summary>
    /// <param name="reply">The answer.</param>
    /// <param name="request">The command it answers, whose caller values are removed from the sentences first.</param>
    /// <returns>The reason.</returns>
    private static PanelRefusalReason Classify(DirectAdminReplyWire reply, DirectAdminCall request)
    {
        return DirectAdminRefusals.Classify(reply.Text, reply.Details, request.CallerInputs);
    }

    /// <summary>Sends one command and reads its answer.</summary>
    /// <param name="request">The command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The flattened answer, or an access refusal when the panel rejected the credentials (HTTP 401 or 403).</returns>
    /// <exception cref="DirectAdminApiException">The panel answered a server error, or something that is not its JSON.</exception>
    private async Task<DirectAdminResult<DirectAdminReplyWire>> SendAsync(DirectAdminCall request, CancellationToken ct)
    {
        var query = new List<KeyValuePair<string, string>> { Pair(DirectAdminFields.Json, DirectAdminFields.Yes) };
        if (request.Method == HttpMethod.Get)
        {
            query.AddRange(request.Arguments);
        }

        using var message = new HttpRequestMessage(request.Method, _endpoint.CommandUri(request.Command, query));
        message.Headers.Authorization = _endpoint.AuthorizationFor(request.ActAs);
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        if (request.Method == HttpMethod.Post)
        {
            message.Content = new FormUrlEncodedContent(request.Arguments);
        }

        using var response = await _http.SendAsync(message, ct);
        var status = (int)response.StatusCode;
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            _logger.LogWarning("DirectAdmin {Command} was not allowed (HTTP {Status}).", request.Command, status);
            return DirectAdminResult<DirectAdminReplyWire>.Refuse(PanelRefusalReason.AccessDenied);
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new DirectAdminApiException(request.Command, status, "unexpected status");
        }

        var body = await response.Content.ReadAsStringAsync(ct);
        return DirectAdminResult<DirectAdminReplyWire>.Ok(DirectAdminReplyReader.Read(request.Command, status, body));
    }
}
