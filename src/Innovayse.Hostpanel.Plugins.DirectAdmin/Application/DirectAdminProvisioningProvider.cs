using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using LoginDetailsResult = Hostpanel.Sdk.Plugins.Results.ValueResult<Hostpanel.Sdk.Plugins.Provisioning.PanelLoginDetails, Hostpanel.Sdk.Plugins.Enums.PanelRefusalReason>;
using PackageListResult = Hostpanel.Sdk.Plugins.Results.ValueResult<System.Collections.Generic.IReadOnlyList<Hostpanel.Sdk.Plugins.Provisioning.PanelPackageDetails>, Hostpanel.Sdk.Plugins.Enums.PanelRefusalReason>;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Application;

/// <summary>
/// The DirectAdmin control panel as a Hostpanel provisioning plugin (<see cref="IProvisioningPanelPlugin"/>, with the
/// login details of <see cref="IProvisioningPanelLoginPlugin"/> and the package listing of
/// <see cref="IProvisioningPanelPackagesPlugin"/>). One
/// instance serves every DirectAdmin server: each call carries its server, and the plugin keeps no state between calls.
/// An account's provisioning reference is its DirectAdmin user name, which the host chooses and stores before the first
/// create, so a repeated create finds the account and answers <see cref="PanelOperationOutcome.AlreadyApplied"/>.
/// Every state change looks at the panel first and acts only when the wanted state is not already there, because
/// DirectAdmin's suspend command is a toggle and a repeat must not undo itself.
/// </summary>
/// <remarks>
/// The plugin signs in as the administrator or reseller whose user name and login key (or password) the host saved with
/// the server, and sees the accounts that user owns. The panel's own sentences are classified into a
/// <see cref="PanelRefusalReason"/> and never returned or logged.
/// </remarks>
public sealed class DirectAdminProvisioningProvider : ProvisioningProviderBase, IProvisioningPanelLoginPlugin, IProvisioningPanelPackagesPlugin
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "directadmin";

    /// <summary>How many accounts one page of <see cref="ListAccountsAsync"/> holds; each costs one request for its configuration.</summary>
    public const int AccountsPerPage = 50;

    /// <summary>The host's transport, the only way the plugin reaches a panel.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>The clock the usage figures are stamped with.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes the provider; called by the plugin activator through its one public constructor.</summary>
    /// <param name="configuration">The configuration the host composed for this plugin; it holds no server data.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="transport">The host's transport, which creates the client every panel request is sent on.</param>
    public DirectAdminProvisioningProvider(
        IConfiguration configuration,
        ILogger<DirectAdminProvisioningProvider> logger,
        IPanelTransport transport)
        : this(configuration, logger, transport, TimeProvider.System)
    {
    }

    /// <summary>Test seam: initializes the provider with a clock the test controls. Internal, so the activator never sees it.</summary>
    /// <param name="configuration">The configuration the host composed for this plugin.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="transport">The host's transport.</param>
    /// <param name="time">The clock usage figures are stamped with.</param>
    internal DirectAdminProvisioningProvider(
        IConfiguration configuration,
        ILogger<DirectAdminProvisioningProvider> logger,
        IPanelTransport transport,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        _transport = transport;
        _time = time;
    }

    /// <inheritdoc/>
    public async Task<PanelCreateResult> CreateAccountAsync(PanelCreateAccountContext context, CancellationToken ct)
    {
        // The plugin serves user accounts only. A reseller is refused and never created as a user in its place.
        if (context.Level == PanelAccountLevel.Reseller)
        {
            Logger.LogWarning(
                "DirectAdmin create for service {ServiceId} was refused before any request: reseller accounts are not supported.",
                context.Service.ServiceId);
            return PanelCreateResult.Refused(PanelRefusalReason.Other);
        }

        var username = context.Username;
        if (!DirectAdminUsernames.IsValid(username))
        {
            return PanelCreateResult.Refused(PanelRefusalReason.UsernameInvalid);
        }

        if (!DirectAdminDomains.IsValid(context.DomainName))
        {
            return PanelCreateResult.Refused(PanelRefusalReason.DomainInvalid);
        }

        // DirectAdmin requires a contact address and the plugin does not invent one: a made up mailbox would be the
        // account's owner address on the panel.
        var email = context.Client.Email;
        if (string.IsNullOrWhiteSpace(email))
        {
            Logger.LogWarning(
                "DirectAdmin create for service {ServiceId} was refused before any request: "
                + "the client has no e-mail address.",
                context.Service.ServiceId);
            return PanelCreateResult.Refused(PanelRefusalReason.Other);
        }

        var api = ApiFor(context.Server);
        if (api is null)
        {
            return PanelCreateResult.Refused(PanelRefusalReason.AccessDenied);
        }

        var users = await api.ListUsersAsync(ct);
        if (users.Refusal is { } listing)
        {
            return PanelCreateResult.Refused(listing);
        }

        if (users.Value.Contains(username, StringComparer.Ordinal))
        {
            return await ExistingAccountAsync(api, username, ct);
        }

        var packages = await api.ListPackagesAsync(ct);
        if (packages.Refusal is { } packaging)
        {
            return PanelCreateResult.Refused(packaging);
        }

        if (!packages.Value.Contains(context.Package.Name, StringComparer.Ordinal))
        {
            return PanelCreateResult.Refused(PanelRefusalReason.PackageUnknown);
        }

        var created = await api.CreateUserAsync(
            new DirectAdminNewUser(username, context.Password, email, context.DomainName, context.Package.Name),
            ct);
        if (created.Refusal is not { } refusal)
        {
            Logger.LogInformation("DirectAdmin account created for service {ServiceId} on server {ServerId}.", context.Service.ServiceId, context.Server.ServerId);
            return PanelCreateResult.Created(username, api.ControlPanelUrl);
        }

        // The answer of an earlier attempt may have been lost, or a concurrent attempt may have won: a refusal is only
        // final when the account is still not there.
        var after = await api.ListUsersAsync(ct);
        if (after.Refusal is null && after.Value.Contains(username, StringComparer.Ordinal))
        {
            return await ExistingAccountAsync(api, username, ct);
        }

        Logger.LogWarning("DirectAdmin refused to create the account of service {ServiceId} ({Reason}).", context.Service.ServiceId, refusal);
        return PanelCreateResult.Refused(refusal);
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> SuspendAccountAsync(PanelSuspendContext context, CancellationToken ct)
    {
        return SetSuspendedAsync(context.Server, context.Service, true, ct);
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> UnsuspendAccountAsync(PanelAccountContext context, CancellationToken ct)
    {
        return SetSuspendedAsync(context.Server, context.Service, false, ct);
    }

    /// <inheritdoc/>
    public async Task<PanelActionResult> TerminateAccountAsync(PanelTerminateContext context, CancellationToken ct)
    {
        // An account the host never got a reference for does not exist, so there is nothing to remove.
        if (context.Service.ProvisioningRef is not { } username)
        {
            return PanelActionResult.AlreadyDone();
        }

        var api = ApiFor(context.Server);
        if (api is null)
        {
            return PanelActionResult.Refused(PanelRefusalReason.AccessDenied);
        }

        var (presence, denied) = await PresenceAsync(api, username, ct);
        if (presence == DirectAdminAccountPresence.Refused)
        {
            return PanelActionResult.Refused(denied ?? PanelRefusalReason.Other);
        }

        if (presence == DirectAdminAccountPresence.Absent)
        {
            return PanelActionResult.AlreadyDone();
        }

        var deleted = await api.DeleteUserAsync(username, ct);
        if (deleted.Refusal is not { } refusal)
        {
            Logger.LogInformation("DirectAdmin account of service {ServiceId} terminated.", context.Service.ServiceId);
            return PanelActionResult.Done();
        }

        // A refused delete is only a failure when the account is still there.
        var (after, _) = await PresenceAsync(api, username, ct);
        return after == DirectAdminAccountPresence.Absent
            ? PanelActionResult.AlreadyDone()
            : PanelActionResult.Refused(refusal);
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> ChangePackageAsync(PanelChangePackageContext context, CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            context.Service,
            PanelActionResult.Refused,
            PanelActionResult.NotFound(),
            async (api, username) =>
            {
                // The account is read first: a repeat after success must answer AlreadyApplied even when the package
                // has since left the reseller's list.
                var current = await api.GetUserAsync(username, ct);
                if (current.Refusal is { } reading)
                {
                    return PanelActionResult.Refused(reading);
                }

                if (string.Equals(current.Value.PackageName, context.Package.Name, StringComparison.Ordinal))
                {
                    return PanelActionResult.AlreadyDone();
                }

                var packages = await api.ListPackagesAsync(ct);
                if (packages.Refusal is { } listing)
                {
                    return PanelActionResult.Refused(listing);
                }

                if (!packages.Value.Contains(context.Package.Name, StringComparer.Ordinal))
                {
                    return PanelActionResult.Refused(PanelRefusalReason.PackageUnknown);
                }

                return ToActionResult(await api.ChangePackageAsync(username, context.Package.Name, ct));
            },
            ct);
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> ChangePasswordAsync(PanelChangePasswordContext context, CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            context.Service,
            PanelActionResult.Refused,
            PanelActionResult.NotFound(),
            async (api, username) => ToActionResult(await api.ChangePasswordAsync(username, context.NewPassword, ct)),
            ct);
    }

    /// <inheritdoc/>
    public Task<PanelSsoResult> CreateSsoLinkAsync(PanelSsoContext context, CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            context.Service,
            PanelSsoResult.Refused,
            PanelSsoResult.NotFound(),
            async (api, username) =>
            {
                var link = await api.CreateLoginUrlAsync(username, ct);
                return link.Refusal is { } refusal ? PanelSsoResult.Refused(refusal) : PanelSsoResult.Issued(link.Value);
            },
            ct);
    }

    /// <inheritdoc/>
    public Task<PanelUsageResult> GetUsageAsync(PanelAccountContext context, CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            context.Service,
            PanelUsageResult.Refused,
            PanelUsageResult.NotFound(),
            async (api, username) =>
            {
                var limits = await api.GetUserAsync(username, ct);
                if (limits.Refusal is { } reading)
                {
                    return PanelUsageResult.Refused(reading);
                }

                var used = await api.GetUsageAsync(username, ct);
                if (used.Refusal is { } measuring)
                {
                    return PanelUsageResult.Refused(measuring);
                }

                // DirectAdmin reports no inode figure, so the inode members stay empty.
                return PanelUsageResult.Read(new PanelUsage(
                    used.Value.DiskBytes,
                    limits.Value.Limits.DiskBytes,
                    used.Value.BandwidthBytes,
                    limits.Value.Limits.BandwidthBytes,
                    _time.GetUtcNow())
                {
                    MailboxesUsed = used.Value.Mailboxes,
                    MailboxesLimit = limits.Value.Limits.Mailboxes,
                    DatabasesUsed = used.Value.Databases,
                    DatabasesLimit = limits.Value.Limits.Databases,
                    DomainsUsed = used.Value.Domains,
                    DomainsLimit = limits.Value.Limits.Domains,
                });
            },
            ct);
    }

    /// <inheritdoc/>
    public Task<LoginDetailsResult> GetLoginDetailsAsync(PanelAccountContext context, CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            context.Service,
            LoginDetailsResult.Refused,
            LoginDetailsResult.NotFound(),
            async (api, username) =>
            {
                var user = await api.GetUserAsync(username, ct);
                if (user.Refusal is { } reading)
                {
                    return LoginDetailsResult.Refused(reading);
                }

                // DirectAdmin never reveals a stored password, so the details carry none. The sign in page is the
                // panel's own address, which holds no credential.
                return LoginDetailsResult.Done(new PanelLoginDetails(username, null, user.Value.Domain, user.Value.IpAddress, api.ControlPanelUrl));
            },
            ct);
    }

    /// <inheritdoc/>
    public async Task<PackageListResult> ListPackagesAsync(PanelListPackagesContext context, CancellationToken ct)
    {
        var api = ApiFor(context.Server);
        if (api is null)
        {
            return PackageListResult.Refused(PanelRefusalReason.AccessDenied);
        }

        var names = await api.ListPackagesAsync(ct);
        if (names.Refusal is { } listing)
        {
            return PackageListResult.Refused(listing);
        }

        var packages = new List<PanelPackageDetails>(names.Value.Count);
        foreach (var name in names.Value)
        {
            var limits = await api.GetPackageAsync(name, ct);
            if (limits.Refusal is { } reading)
            {
                // A listing that misses a package would hide it from the admin, so any refusal refuses the whole listing.
                return PackageListResult.Refused(reading);
            }

            // DirectAdmin reports no inode figure for a package, so the inode limit is empty.
            packages.Add(new PanelPackageDetails(
                name,
                limits.Value.DiskBytes,
                limits.Value.BandwidthBytes,
                null,
                limits.Value.Mailboxes,
                limits.Value.Databases,
                limits.Value.Domains));
        }

        return PackageListResult.Done(packages);
    }

    /// <inheritdoc/>
    public async Task<PanelConnectionTestResult> TestConnectionAsync(PanelTestConnectionContext context, CancellationToken ct)
    {
        var api = ApiFor(context.Server);
        if (api is null)
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured);
        }

        try
        {
            if (!await api.CheckLoginAsync(ct))
            {
                return PanelConnectionTestResult.Failed(PanelConnectionOutcome.AuthenticationFailed);
            }

            var users = await api.ListUsersAsync(ct);
            if (users.Refusal is not { } refusal)
            {
                return PanelConnectionTestResult.Connected(null, users.Value.Count);
            }

            // Credentials the panel will not let list accounts are an authentication failure; any other refusal means
            // the panel did not answer as a DirectAdmin API does.
            return PanelConnectionTestResult.Failed(
                refusal == PanelRefusalReason.AccessDenied ? PanelConnectionOutcome.AuthenticationFailed : PanelConnectionOutcome.Unreachable);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // Finding out that the panel cannot be reached is this operation's purpose, so it answers instead of throwing.
            // Only the exception type is logged: its text could name the address that was refused.
            Logger.LogWarning("DirectAdmin connection test failed for server {ServerId} ({ErrorType}).", context.Server.ServerId, ex.GetType().Name);
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }
    }

    /// <inheritdoc/>
    public async Task<PanelAccountListResult> ListAccountsAsync(PanelListAccountsContext context, CancellationToken ct)
    {
        // The plugin serves user accounts only; it never lists users as if they were the resellers that were asked for.
        if (context.Level == PanelAccountLevel.Reseller)
        {
            return PanelAccountListResult.Refused(PanelRefusalReason.Other);
        }

        var api = ApiFor(context.Server);
        if (api is null)
        {
            return PanelAccountListResult.Refused(PanelRefusalReason.AccessDenied);
        }

        var users = await api.ListUsersAsync(ct);
        if (users.Refusal is { } listing)
        {
            return PanelAccountListResult.Refused(listing);
        }

        // The cursor is the last user name of the previous page, so the listing stays complete and free of repeats
        // even when accounts are created or removed between two pages.
        var window = users.Value
            .Where(username => context.Cursor is null || string.CompareOrdinal(username, context.Cursor) > 0)
            .OrderBy(username => username, StringComparer.Ordinal)
            .Take(AccountsPerPage + 1)
            .ToList();
        var page = window.Take(AccountsPerPage).ToList();

        var accounts = new List<PanelAccount>(page.Count);
        foreach (var username in page)
        {
            var user = await api.GetUserAsync(username, ct);
            if (user.Refusal is { } reading)
            {
                // An account removed since the listing is not a failure of the listing; it is simply no longer there.
                var (presence, _) = await PresenceAsync(api, username, ct);
                if (presence == DirectAdminAccountPresence.Absent)
                {
                    continue;
                }

                return PanelAccountListResult.Refused(reading);
            }

            var status = user.Value.Suspended ? PanelAccountStatus.Suspended : PanelAccountStatus.Active;
            accounts.Add(new PanelAccount(username, user.Value.Domain, status, user.Value.PackageName, api.ControlPanelUrl));
        }

        var next = window.Count > AccountsPerPage ? page[^1] : null;
        return PanelAccountListResult.Page(accounts, next);
    }

    /// <summary>Turns a command result into the answer of an operation that returns nothing else.</summary>
    /// <param name="result">What the panel answered.</param>
    /// <returns><c>Succeeded</c>, or a refusal with its reason.</returns>
    private static PanelActionResult ToActionResult(DirectAdminResult result)
    {
        return result.Refusal is { } refusal ? PanelActionResult.Refused(refusal) : PanelActionResult.Done();
    }

    /// <summary>Builds the client for a server.</summary>
    /// <param name="server">The server the host saved.</param>
    /// <returns>The client, or <see langword="null"/> when the saved server cannot be called (no user, no token, an unusable address).</returns>
    private IDirectAdminApi? ApiFor(PanelServerConnection server)
    {
        var endpoint = DirectAdminEndpoint.TryCreate(server);
        if (endpoint is null)
        {
            return null;
        }

        // The server is passed so the operator's "accept a self signed certificate" setting applies to this panel.
        return new DirectAdminApiClient(_transport.CreateClient(server), endpoint, new PluginHttp(_time), Logger);
    }

    /// <summary>Answers the existing account of a create that found its user name already taken.</summary>
    /// <param name="api">The client of the server.</param>
    /// <param name="username">The user name, which is the reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>AlreadyApplied</c> with the reference and the account's domain, so the host can tell its own earlier attempt from a stranger's account.</returns>
    private static async Task<PanelCreateResult> ExistingAccountAsync(IDirectAdminApi api, string username, CancellationToken ct)
    {
        var user = await api.GetUserAsync(username, ct);
        var domain = user.Refusal is null ? user.Value.Domain : null;
        return PanelCreateResult.AlreadyExists(username, domain, api.ControlPanelUrl);
    }

    /// <summary>
    /// Finds out whether the panel holds the account of a reference. It reads the list of users instead of asking for the
    /// one account, because DirectAdmin answers the same generic error for an account that does not exist and for one the
    /// signed in user does not own, so a single read could not tell a missing account from a refusal without reading the
    /// panel's sentence. The list is the accounts the user owns.
    /// </summary>
    /// <param name="api">The client of the server.</param>
    /// <param name="username">The reference, or <see langword="null"/> when the host has none (then there is no account).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The presence and, for a refused listing, the reason.</returns>
    private static async Task<(DirectAdminAccountPresence Presence, PanelRefusalReason? Reason)> PresenceAsync(
        IDirectAdminApi api,
        string? username,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return (DirectAdminAccountPresence.Absent, null);
        }

        var users = await api.ListUsersAsync(ct);
        if (users.Refusal is { } refusal)
        {
            return (DirectAdminAccountPresence.Refused, refusal);
        }

        return users.Value.Contains(username, StringComparer.Ordinal)
            ? (DirectAdminAccountPresence.Present, null)
            : (DirectAdminAccountPresence.Absent, null);
    }

    /// <summary>
    /// Runs an operation on an account the panel holds. An unusable server and a listing the panel refuses end as a
    /// refusal, and an account the panel does not hold ends as the operation's own "not found" answer.
    /// </summary>
    /// <typeparam name="TResult">The result type of the operation.</typeparam>
    /// <param name="server">The server the account lives on.</param>
    /// <param name="service">The service and its account reference.</param>
    /// <param name="refused">Builds the operation's refusal from a reason.</param>
    /// <param name="whenAbsent">The answer when the panel holds no such account.</param>
    /// <param name="act">The operation itself, given the client and the user name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The operation's answer.</returns>
    private async Task<TResult> OnAccountAsync<TResult>(
        PanelServerConnection server,
        PanelService service,
        Func<PanelRefusalReason, TResult> refused,
        TResult whenAbsent,
        Func<IDirectAdminApi, string, Task<TResult>> act,
        CancellationToken ct)
    {
        var api = ApiFor(server);
        if (api is null)
        {
            return refused(PanelRefusalReason.AccessDenied);
        }

        var (presence, denied) = await PresenceAsync(api, service.ProvisioningRef, ct);
        if (presence == DirectAdminAccountPresence.Refused)
        {
            return refused(denied ?? PanelRefusalReason.Other);
        }

        if (presence == DirectAdminAccountPresence.Absent || service.ProvisioningRef is null)
        {
            return whenAbsent;
        }

        return await act(api, service.ProvisioningRef);
    }

    /// <summary>Moves an account to the suspended or the active state, and leaves it alone when it is there already.</summary>
    /// <param name="server">The server the account lives on.</param>
    /// <param name="service">The service and its account reference.</param>
    /// <param name="suspended"><see langword="true"/> to suspend, <see langword="false"/> to unsuspend.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>Succeeded</c>, <c>AlreadyApplied</c>, <c>NotFound</c> or a refusal.</returns>
    private Task<PanelActionResult> SetSuspendedAsync(PanelServerConnection server, PanelService service, bool suspended, CancellationToken ct)
    {
        return OnAccountAsync(
            server,
            service,
            PanelActionResult.Refused,
            PanelActionResult.NotFound(),
            async (api, username) =>
            {
                var current = await api.GetUserAsync(username, ct);
                if (current.Refusal is { } reading)
                {
                    return PanelActionResult.Refused(reading);
                }

                // The panel's command toggles, so it is sent only when the account is not in the wanted state yet.
                if (current.Value.Suspended == suspended)
                {
                    return PanelActionResult.AlreadyDone();
                }

                var changed = await api.SetSuspendedAsync(username, suspended, ct);
                if (changed.Refusal is null)
                {
                    return PanelActionResult.Done();
                }

                // The answer may have been an error although the panel did it: read the state again before refusing.
                var after = await api.GetUserAsync(username, ct);
                return after.Refusal is null && after.Value.Suspended == suspended
                    ? PanelActionResult.AlreadyDone()
                    : ToActionResult(changed);
            },
            ct);
    }
}
