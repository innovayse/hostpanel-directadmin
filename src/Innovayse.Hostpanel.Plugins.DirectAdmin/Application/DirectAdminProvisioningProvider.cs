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
/// <see cref="IProvisioningPanelPackagesPlugin"/>, the account name rules of <see cref="IProvisioningPanelAccountRulesPlugin"/>
/// and the reseller accounts of <see cref="IProvisioningPanelResellerPlugin"/>). One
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
public sealed class DirectAdminProvisioningProvider : ProvisioningProviderBase, IProvisioningPanelLoginPlugin, IProvisioningPanelPackagesPlugin, IProvisioningPanelAccountRulesPlugin, IProvisioningPanelResellerPlugin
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
    public Task<PanelCreateResult> CreateAccountAsync(PanelCreateAccountContext context, CancellationToken ct)
    {
        // The level the host asks for decides the kind of account, so a reseller is never created as a user in its place.
        return CreateAsync(context, context.Level == PanelAccountLevel.Reseller, ct);
    }

    /// <inheritdoc/>
    public Task<PanelCreateResult> CreateResellerAsync(PanelCreateAccountContext context, CancellationToken ct)
    {
        return CreateAsync(context, true, ct);
    }

    /// <inheritdoc/>
    public Task<PanelAccountNamesCheck> CheckAccountNamesAsync(PanelAccountNamesContext context, CancellationToken ct)
    {
        // The panel's fixed rules only, with no request: a name that was not given is not checked and reads accepted.
        var username = context.Username is null || DirectAdminUsernames.IsValid(context.Username);
        var domain = context.DomainName is null || DirectAdminDomains.IsValid(context.DomainName);
        return Task.FromResult(new PanelAccountNamesCheck(username, domain));
    }

    /// <summary>Creates a user or a reseller account, idempotent on the user name.</summary>
    /// <param name="context">The server, service, client, package, domain, user name and initial password.</param>
    /// <param name="reseller"><see langword="true"/> to create a reseller account, <see langword="false"/> for a user.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Created, already existing or refused.</returns>
    private async Task<PanelCreateResult> CreateAsync(PanelCreateAccountContext context, bool reseller, CancellationToken ct)
    {
        var username = context.Username;
        if (!DirectAdminUsernames.IsValid(username))
        {
            return PanelCreateResult.Refused(PanelRefusalReason.UsernameInvalid);
        }

        if (!DirectAdminDomains.IsValid(context.DomainName))
        {
            return PanelCreateResult.Refused(PanelRefusalReason.DomainInvalid);
        }

        // An address option that is not an address is refused before any request, never silently replaced by "assign".
        if (!DirectAdminProductOptions.TryReadAddress(context.ProductOptions, out var address))
        {
            Logger.LogWarning(
                "DirectAdmin create for service {ServiceId} was refused before any request: the ip product option is not an address.",
                context.Service.ServiceId);
            return PanelCreateResult.Refused(PanelRefusalReason.Other);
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

        var wanted = reseller ? DirectAdminAccountKind.Reseller : DirectAdminAccountKind.User;
        var (held, listing) = await ListedKindAsync(api, username, ct);
        if (listing is { } listed)
        {
            return PanelCreateResult.Refused(listed);
        }

        if (held != DirectAdminAccountKind.None)
        {
            return await ExistingAccountAsync(api, username, held, wanted, ct);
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
            new DirectAdminNewUser(username, context.Password, email, context.DomainName, context.Package.Name, address, reseller),
            ct);
        if (created.Refusal is not { } refusal)
        {
            Logger.LogInformation("DirectAdmin account created for service {ServiceId} on server {ServerId}.", context.Service.ServiceId, context.Server.ServerId);
            return PanelCreateResult.Created(username, api.ControlPanelUrl);
        }

        // The answer of an earlier attempt may have been lost, or a concurrent attempt may have won: a refusal is only
        // final when the account is still not there.
        var (after, afterListing) = await ListedKindAsync(api, username, ct);
        if (afterListing is null && after != DirectAdminAccountKind.None)
        {
            return await ExistingAccountAsync(api, username, after, wanted, ct);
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

        var found = await LocateAsync(api, username, ct);
        if (found.Presence == DirectAdminAccountPresence.Refused)
        {
            return PanelActionResult.Refused(found.Reason ?? PanelRefusalReason.Other);
        }

        if (found.Presence == DirectAdminAccountPresence.Absent)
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
        var after = await LocateAsync(api, username, ct);
        return after.Presence == DirectAdminAccountPresence.Absent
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
            async (api, username, current) =>
            {
                // The account was read first: a repeat after success must answer AlreadyApplied even when the package
                // has since left the reseller's list.
                if (string.Equals(current.PackageName, context.Package.Name, StringComparison.Ordinal))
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
            async (api, username, _) => ToActionResult(await api.ChangePasswordAsync(username, context.NewPassword, ct)),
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
            async (api, username, _) =>
            {
                // A target the plugin cannot vouch for is dropped and the landing page opens, as the contract allows.
                var target = DirectAdminPaths.IsAccepted(context.TargetPath) ? context.TargetPath : null;
                var link = await api.CreateLoginUrlAsync(username, target, ct);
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
            async (api, username, limits) =>
            {
                var used = await api.GetUsageAsync(username, ct);
                if (used.Refusal is { } measuring)
                {
                    return PanelUsageResult.Refused(measuring);
                }

                // DirectAdmin reports no inode figure, so the inode members stay empty.
                return PanelUsageResult.Read(new PanelUsage(
                    used.Value.DiskBytes,
                    limits.Limits.DiskBytes,
                    used.Value.BandwidthBytes,
                    limits.Limits.BandwidthBytes,
                    _time.GetUtcNow())
                {
                    MailboxesUsed = used.Value.Mailboxes,
                    MailboxesLimit = limits.Limits.Mailboxes,
                    DatabasesUsed = used.Value.Databases,
                    DatabasesLimit = limits.Limits.Databases,
                    DomainsUsed = used.Value.Domains,
                    DomainsLimit = limits.Limits.Domains,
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
            (api, username, user) =>
            {
                // DirectAdmin never reveals a stored password, so the details carry none. The sign in page is the
                // panel's own address, which holds no credential.
                return Task.FromResult(LoginDetailsResult.Done(new PanelLoginDetails(username, null, user.Domain, user.IpAddress, api.ControlPanelUrl)));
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
            // A server without a user or a secret has nothing to test with; any other unusable server (its address) is not configured.
            return PanelConnectionTestResult.Failed(
                DirectAdminEndpoint.HasCredentials(context.Server) ? PanelConnectionOutcome.NotConfigured : PanelConnectionOutcome.CredentialsMissing);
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
    public Task<PanelAccountListResult> ListAccountsAsync(PanelListAccountsContext context, CancellationToken ct)
    {
        return ListPageAsync(context, context.Level == PanelAccountLevel.Reseller, ct);
    }

    /// <inheritdoc/>
    public Task<PanelAccountListResult> ListResellersAsync(PanelListAccountsContext context, CancellationToken ct)
    {
        return ListPageAsync(context, true, ct);
    }

    /// <summary>Lists one page of the users or of the resellers the credentials own.</summary>
    /// <param name="context">The server and the cursor of the page wanted.</param>
    /// <param name="resellers"><see langword="true"/> to list the reseller accounts, <see langword="false"/> for the users.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A page, or a refusal.</returns>
    private async Task<PanelAccountListResult> ListPageAsync(PanelListAccountsContext context, bool resellers, CancellationToken ct)
    {
        var api = ApiFor(context.Server);
        if (api is null)
        {
            return PanelAccountListResult.Refused(PanelRefusalReason.AccessDenied);
        }

        var names = resellers ? await api.ListResellersAsync(ct) : await api.ListUsersAsync(ct);
        if (names.Refusal is { } listing)
        {
            return PanelAccountListResult.Refused(listing);
        }

        // The cursor is the last user name of the previous page, so the listing stays complete and free of repeats
        // even when accounts are created or removed between two pages.
        var window = names.Value
            .Where(username => context.Cursor is null || string.CompareOrdinal(username, context.Cursor) > 0)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(username => username, StringComparer.Ordinal)
            .Take(AccountsPerPage + 1)
            .ToList();
        var page = window.Take(AccountsPerPage).ToList();

        // DirectAdmin has no command that returns the configuration of several users at once, so each account of the page
        // costs one read; the page size bounds the cost of a call.
        var accounts = new List<PanelAccount>(page.Count);
        foreach (var username in page)
        {
            var found = await LocateAsync(api, username, ct);
            if (found.Presence == DirectAdminAccountPresence.Absent)
            {
                // An account removed since the listing is not a failure of the listing; it is simply no longer there.
                continue;
            }

            if (found.User is not { } user)
            {
                return PanelAccountListResult.Refused(found.Reason ?? PanelRefusalReason.Other);
            }

            var status = user.Suspended ? PanelAccountStatus.Suspended : PanelAccountStatus.Active;
            accounts.Add(new PanelAccount(username, user.Domain, status, user.PackageName, api.ControlPanelUrl));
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
    /// <param name="held">The kind of account the panel holds under the user name.</param>
    /// <param name="wanted">The kind of account the create asked for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> with the reference and the account's domain when the kinds agree, so the host can tell its own
    /// earlier attempt from a stranger's account; a refusal when the name is held by the other kind of account, because the
    /// create never leaves an ordinary account standing in for a reseller or the other way round.
    /// </returns>
    private static async Task<PanelCreateResult> ExistingAccountAsync(
        IDirectAdminApi api,
        string username,
        DirectAdminAccountKind held,
        DirectAdminAccountKind wanted,
        CancellationToken ct)
    {
        if (held != wanted)
        {
            return PanelCreateResult.Refused(PanelRefusalReason.Other);
        }

        var user = await api.GetUserAsync(username, ct);
        var domain = user.Refusal is null ? user.Value.Domain : null;
        return PanelCreateResult.AlreadyExists(username, domain, api.ControlPanelUrl);
    }

    /// <summary>
    /// Finds an account on the panel. The account is asked for by name first, which is one request whatever the size of the
    /// reseller. Only when that read is refused is the list of accounts read, because DirectAdmin answers the same generic
    /// error for an account that does not exist and for one the signed in user does not own, so the refusal alone could not
    /// tell a missing account from one that cannot be read without reading the panel's sentence.
    /// </summary>
    /// <param name="api">The client of the server.</param>
    /// <param name="username">The reference, or <see langword="null"/> when the host has none (then there is no account).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The account with its configuration, its absence, or the reason the panel would not say.</returns>
    private static async Task<DirectAdminLookup> LocateAsync(IDirectAdminApi api, string? username, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return DirectAdminLookup.Absent;
        }

        var user = await api.GetUserAsync(username, ct);
        if (user.Refusal is not { } refusal)
        {
            return DirectAdminLookup.Present(user.Value);
        }

        // Rejected credentials are not a missing account, and the list would be refused the same way.
        if (refusal == PanelRefusalReason.AccessDenied)
        {
            return DirectAdminLookup.Refused(refusal);
        }

        var (kind, listing) = await ListedKindAsync(api, username, ct);
        if (listing is { } denied)
        {
            return DirectAdminLookup.Refused(denied);
        }

        // An account that is listed but cannot be read is a refusal of the read, not an absent account.
        return kind == DirectAdminAccountKind.None ? DirectAdminLookup.Absent : DirectAdminLookup.Refused(refusal);
    }

    /// <summary>
    /// Reads which kind of account the panel lists under a user name, from the lists of users and of resellers. A reseller may
    /// be listed in both, and then it is a reseller. Credentials that may not list resellers (a reseller's own login) see
    /// no reseller, so a refusal of that list is read as an empty list, while a refusal of the list of users is returned.
    /// </summary>
    /// <param name="api">The client of the server.</param>
    /// <param name="username">The user name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The kind, or the reason the list of users was refused.</returns>
    private static async Task<(DirectAdminAccountKind Kind, PanelRefusalReason? Refusal)> ListedKindAsync(
        IDirectAdminApi api,
        string username,
        CancellationToken ct)
    {
        var users = await api.ListUsersAsync(ct);
        if (users.Refusal is { } refusal)
        {
            return (DirectAdminAccountKind.None, refusal);
        }

        var resellers = await api.ListResellersAsync(ct);
        if (resellers.Refusal is null && resellers.Value.Contains(username, StringComparer.Ordinal))
        {
            return (DirectAdminAccountKind.Reseller, null);
        }

        return users.Value.Contains(username, StringComparer.Ordinal)
            ? (DirectAdminAccountKind.User, null)
            : (DirectAdminAccountKind.None, null);
    }

    /// <summary>
    /// Runs an operation on an account the panel holds. An unusable server and an account the panel would not describe end as
    /// a refusal, and an account the panel does not hold ends as the operation's own "not found" answer.
    /// </summary>
    /// <typeparam name="TResult">The result type of the operation.</typeparam>
    /// <param name="server">The server the account lives on.</param>
    /// <param name="service">The service and its account reference.</param>
    /// <param name="refused">Builds the operation's refusal from a reason.</param>
    /// <param name="whenAbsent">The answer when the panel holds no such account.</param>
    /// <param name="act">The operation itself, given the client, the user name and the account's configuration just read.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The operation's answer.</returns>
    private async Task<TResult> OnAccountAsync<TResult>(
        PanelServerConnection server,
        PanelService service,
        Func<PanelRefusalReason, TResult> refused,
        TResult whenAbsent,
        Func<IDirectAdminApi, string, DirectAdminUser, Task<TResult>> act,
        CancellationToken ct)
    {
        var api = ApiFor(server);
        if (api is null)
        {
            return refused(PanelRefusalReason.AccessDenied);
        }

        var found = await LocateAsync(api, service.ProvisioningRef, ct);
        if (found.Presence == DirectAdminAccountPresence.Refused)
        {
            return refused(found.Reason ?? PanelRefusalReason.Other);
        }

        if (found.User is not { } user || service.ProvisioningRef is not { } username)
        {
            return whenAbsent;
        }

        return await act(api, username, user);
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
            async (api, username, current) =>
            {
                // The panel's command toggles, so it is sent only when the account is not in the wanted state yet.
                if (current.Suspended == suspended)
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
