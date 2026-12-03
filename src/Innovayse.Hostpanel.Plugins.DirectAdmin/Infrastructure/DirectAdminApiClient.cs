using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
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

    /// <summary>The largest answer the plugin reads, in bytes; a large user list stays below it.</summary>
    private const int MaxBodyBytes = 8 * 1024 * 1024;

    /// <summary>How long one command may take, from the first byte sent to the last byte of the answer read.</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>The client from the host's transport; the host owns its connection pool.</summary>
    private readonly HttpClient _http;

    /// <summary>Sends the requests and reads the answers with a deadline, a size limit and one kind of fault.</summary>
    private readonly PluginHttp _pluginHttp;

    /// <summary>Where the server answers and the credentials the requests are signed with.</summary>
    private readonly DirectAdminEndpoint _endpoint;

    /// <summary>Structured logger; it never receives a credential, a name or a panel sentence.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes the client.</summary>
    /// <param name="http">The client created by the host's transport for this operation.</param>
    /// <param name="endpoint">Where the server answers and the credentials to sign with.</param>
    /// <param name="pluginHttp">Sends the requests and reads the answers with a deadline and a size limit.</param>
    /// <param name="logger">Structured logger.</param>
    public DirectAdminApiClient(HttpClient http, DirectAdminEndpoint endpoint, PluginHttp pluginHttp, ILogger logger)
    {
        _http = http;
        _pluginHttp = pluginHttp;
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
    public Task<DirectAdminResult<IReadOnlyList<string>>> ListResellersAsync(CancellationToken ct)
    {
        return QueryAsync(new DirectAdminCall(HttpMethod.Get, DirectAdminCommands.ShowResellers, [], []), reply => reply.List, ct);
    }

    /// <inheritdoc/>
    public Task<DirectAdminResult<IReadOnlyList<string>>> ListPackagesAsync(CancellationToken ct)
    {
        return QueryAsync(new DirectAdminCall(HttpMethod.Get, DirectAdminCommands.ShowPackages, [], []), reply => reply.List, ct);
    }

    /// <inheritdoc/>
    public Task<DirectAdminResult<DirectAdminUser>> GetUserAsync(string username, CancellationToken ct)
    {
        var call = new DirectAdminCall(
            HttpMethod.Get,
            DirectAdminCommands.ShowUserConfig,
            [Pair(DirectAdminFields.User, username)],
            [username]);
        return QueryAsync(
            call,
            reply => new DirectAdminUser(
                reply.Field(DirectAdminFields.Domain),
                reply.Field(DirectAdminFields.Package),
                reply.Field(DirectAdminFields.Suspended) == DirectAdminFields.Yes,
                reply.Field(DirectAdminFields.Ip),
                ReadFigures(reply)),
            ct);
    }

    /// <inheritdoc/>
    public Task<DirectAdminResult<DirectAdminFigures>> GetPackageAsync(string packageName, CancellationToken ct)
    {
        var call = new DirectAdminCall(
            HttpMethod.Get,
            DirectAdminCommands.ShowPackages,
            [Pair(DirectAdminFields.Package, packageName)],
            [packageName]);
        return QueryAsync(call, ReadFigures, ct);
    }

    /// <inheritdoc/>
    public Task<DirectAdminResult<DirectAdminFigures>> GetUsageAsync(string username, CancellationToken ct)
    {
        var call = new DirectAdminCall(
            HttpMethod.Get,
            DirectAdminCommands.ShowUserUsage,
            [Pair(DirectAdminFields.User, username)],
            [username]);
        return QueryAsync(call, ReadFigures, ct);
    }

    /// <inheritdoc/>
    public Task<DirectAdminResult> CreateUserAsync(DirectAdminNewUser user, CancellationToken ct)
    {
        return CommandAsync(
            new DirectAdminCall(
                HttpMethod.Post,
                user.IsReseller ? DirectAdminCommands.AccountReseller : DirectAdminCommands.AccountUser,
                [
                    Pair(DirectAdminFields.Action, DirectAdminFields.ActionCreate),
                    Pair(DirectAdminFields.Add, DirectAdminFields.AddSubmit),
                    Pair(DirectAdminFields.Username, user.Username),
                    Pair(DirectAdminFields.Email, user.Email),
                    Pair(DirectAdminFields.Password, user.Password),
                    Pair(DirectAdminFields.PasswordConfirmation, user.Password),
                    Pair(DirectAdminFields.Domain, user.Domain),
                    Pair(DirectAdminFields.Package, user.PackageName),
                    Pair(DirectAdminFields.Ip, user.IsReseller ? DirectAdminFields.IpAssign : user.IpAddress ?? DirectAdminFields.IpAssign),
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
    public Task<DirectAdminResult<string>> CreateLoginUrlAsync(string username, string? targetPath, CancellationToken ct)
    {
        // The key is created as the account itself (reseller|user), so the address signs in to that account only.
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(KeyBytes)).ToLowerInvariant();
        var name = KeyNamePrefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(KeyNameBytes)).ToLowerInvariant();
        var call = new DirectAdminCall(
            HttpMethod.Post,
            DirectAdminCommands.LoginKeys,
            [
                Pair(DirectAdminFields.Action, DirectAdminFields.ActionCreate),
                Pair(DirectAdminFields.KeyType, DirectAdminFields.KeyTypeOneTimeUrl),
                Pair(DirectAdminFields.KeyName, name),
                Pair(DirectAdminFields.Key, secret),
                Pair(DirectAdminFields.KeyConfirmation, secret),
                Pair(DirectAdminFields.Expiry, DirectAdminFields.ExpiryFiveMinutes),
                Pair(DirectAdminFields.RedirectUrl, targetPath ?? DirectAdminFields.RedirectRoot),
            ],
            [username, name, secret],
            username);
        return ReadAsync(call, ReadLoginUrl, ct);
    }

    /// <summary>Builds one argument.</summary>
    /// <param name="name">The argument name.</param>
    /// <param name="value">The argument value in clear text.</param>
    /// <returns>The pair.</returns>
    private static KeyValuePair<string, string> Pair(string name, string value)
    {
        return new KeyValuePair<string, string>(name, value);
    }

    /// <summary>
    /// Reads the five figures out of an answer. A configuration and a package carry them as the amounts allowed and a usage
    /// report as the amounts in use, under the same member names, so one reader serves all three.
    /// </summary>
    /// <param name="reply">The answer, which carries no error.</param>
    /// <returns>The figures; each is <see langword="null"/> when the answer has no usable figure for it.</returns>
    private static DirectAdminFigures ReadFigures(DirectAdminReplyWire reply)
    {
        return new DirectAdminFigures(
            DirectAdminMegabytes.ToBytes(reply.Field(DirectAdminFields.Quota)),
            DirectAdminMegabytes.ToBytes(reply.Field(DirectAdminFields.Bandwidth)),
            DirectAdminCounts.ToCount(reply.Field(DirectAdminFields.Emails)),
            DirectAdminCounts.ToCount(reply.Field(DirectAdminFields.Databases)),
            DirectAdminCounts.ToCount(reply.Field(DirectAdminFields.VirtualDomains)));
    }

    /// <summary>Reads the sign in address out of the answer to the key command.</summary>
    /// <param name="reply">The answer, which carries no error.</param>
    /// <returns>The absolute http or https address, or a refusal when the answer holds none.</returns>
    private DirectAdminResult<string> ReadLoginUrl(DirectAdminReplyWire reply)
    {
        var url = reply.Field(DirectAdminFields.Url);
        var usable = Uri.TryCreate(url, UriKind.Absolute, out var address)
            && (address.Scheme == Uri.UriSchemeHttps || address.Scheme == Uri.UriSchemeHttp);
        if (!usable || url is null)
        {
            _logger.LogWarning("DirectAdmin {Command} answered no usable sign in address.", DirectAdminCommands.LoginKeys);
            return DirectAdminResult<string>.Refuse(PanelRefusalReason.Other);
        }

        return DirectAdminResult<string>.Ok(url);
    }

    /// <summary>Sends a command that returns nothing and turns the answer into accepted or a classified refusal.</summary>
    /// <param name="call">The command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the reason the panel refused.</returns>
    private async Task<DirectAdminResult> CommandAsync(DirectAdminCall call, CancellationToken ct)
    {
        var sent = await SendAsync(call, ct);
        if (sent.Refusal is { } denied)
        {
            return DirectAdminResult.Refuse(denied);
        }

        return sent.Value.Failed ? DirectAdminResult.Refuse(Classify(sent.Value, call)) : DirectAdminResult.Accept();
    }

    /// <summary>Sends a command that returns a value and turns the answer into that value or a classified refusal.</summary>
    /// <typeparam name="T">The kind of value.</typeparam>
    /// <param name="call">The command.</param>
    /// <param name="read">Reads the value from an answer that carries no error.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The value, or the reason the panel refused.</returns>
    private Task<DirectAdminResult<T>> QueryAsync<T>(DirectAdminCall call, Func<DirectAdminReplyWire, T> read, CancellationToken ct)
        where T : class
    {
        return ReadAsync(call, reply => DirectAdminResult<T>.Ok(read(reply)), ct);
    }

    /// <summary>
    /// Sends a command that returns a value and turns the answer into what <paramref name="read"/> makes of it, or into a
    /// classified refusal when the panel reported an error. The reader may refuse too, for an answer that has no usable value.
    /// </summary>
    /// <typeparam name="T">The kind of value.</typeparam>
    /// <param name="call">The command.</param>
    /// <param name="read">Reads the value, or a refusal, from an answer that carries no error.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The value, or the reason the panel refused.</returns>
    private async Task<DirectAdminResult<T>> ReadAsync<T>(DirectAdminCall call, Func<DirectAdminReplyWire, DirectAdminResult<T>> read, CancellationToken ct)
        where T : class
    {
        var sent = await SendAsync(call, ct);
        if (sent.Refusal is { } denied)
        {
            return DirectAdminResult<T>.Refuse(denied);
        }

        return sent.Value.Failed ? DirectAdminResult<T>.Refuse(Classify(sent.Value, call)) : read(sent.Value);
    }

    /// <summary>Picks the refusal reason for an answer that carries an error.</summary>
    /// <param name="reply">The answer.</param>
    /// <param name="call">The command it answers, whose caller values are removed from the sentences first.</param>
    /// <returns>The reason.</returns>
    private static PanelRefusalReason Classify(DirectAdminReplyWire reply, DirectAdminCall call)
    {
        return DirectAdminRefusals.Classify(reply.Text, reply.Details, call.CallerInputs);
    }

    /// <summary>Sends one command and reads its answer.</summary>
    /// <param name="call">The command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The flattened answer, or an access refusal when the panel rejected the credentials (HTTP 401 or 403).</returns>
    /// <exception cref="DirectAdminApiException">
    /// The panel answered a server error, or something that is not its JSON, or the request failed at the transport,
    /// timed out, came back from another host, or the answer was larger than the limit.
    /// </exception>
    private async Task<DirectAdminResult<DirectAdminReplyWire>> SendAsync(DirectAdminCall call, CancellationToken ct)
    {
        var query = new List<KeyValuePair<string, string>> { Pair(DirectAdminFields.Json, DirectAdminFields.Yes) };
        if (call.Method == HttpMethod.Get)
        {
            query.AddRange(call.Arguments);
        }

        using var message = new HttpRequestMessage(call.Method, _endpoint.CommandUri(call.Command, query));
        message.Headers.Authorization = _endpoint.AuthorizationFor(call.ActAs);
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        if (call.Method == HttpMethod.Post)
        {
            message.Content = new FormUrlEncodedContent(call.Arguments);
        }

        try
        {
            using var response = await _pluginHttp.SendAsync(_http, message, RequestTimeout, ct);
            PluginHttp.EnsureFinalHost(response, _endpoint.BaseAddress);
            var status = (int)response.StatusCode;
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                _logger.LogWarning("DirectAdmin {Command} was not allowed (HTTP {Status}).", call.Command, status);
                return DirectAdminResult<DirectAdminReplyWire>.Refuse(PanelRefusalReason.AccessDenied);
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new DirectAdminApiException(call.Command, status, "unexpected status");
            }

            var bytes = await _pluginHttp.ReadBoundedAsync(response, MaxBodyBytes, RequestTimeout, ct);
            return DirectAdminResult<DirectAdminReplyWire>.Ok(
                DirectAdminReplyReader.Read(call.Command, status, Encoding.UTF8.GetString(bytes)));
        }
        catch (PluginHttpException ex)
        {
            throw new DirectAdminApiException(call.Command, ex.Fault);
        }
    }
}
