using Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Application.Interfaces;

/// <summary>
/// The calls the plugin makes to one DirectAdmin server, in the plugin's own terms. A refusal of the panel, and a
/// credential the panel does not accept, come back as a refused result; a failure that leaves the outcome unknown
/// (the panel could not be reached, or answered something that is not its API) is an exception.
/// </summary>
public interface IDirectAdminApi
{
    /// <summary>Gets the address of the panel's login page: a plain address that carries no session or token.</summary>
    string ControlPanelUrl { get; }

    /// <summary>Asks the panel whether it accepts the credentials, without changing anything.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the credentials are accepted.</returns>
    Task<bool> CheckLoginAsync(CancellationToken ct);

    /// <summary>Lists the user names of the accounts the credentials own.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The user names, in the order the panel gave them, or a refusal.</returns>
    Task<DirectAdminResult<IReadOnlyList<string>>> ListUsersAsync(CancellationToken ct);

    /// <summary>Lists the user names of the reseller accounts the credentials own.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The user names, in the order the panel gave them, or a refusal.</returns>
    Task<DirectAdminResult<IReadOnlyList<string>>> ListResellersAsync(CancellationToken ct);

    /// <summary>Lists the names of the packages the credentials may create accounts on.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The package names, or a refusal.</returns>
    Task<DirectAdminResult<IReadOnlyList<string>>> ListPackagesAsync(CancellationToken ct);

    /// <summary>Reads the configuration of one account.</summary>
    /// <param name="username">The user name of the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The account, or a refusal.</returns>
    Task<DirectAdminResult<DirectAdminUser>> GetUserAsync(string username, CancellationToken ct);

    /// <summary>Reads the limits of one package.</summary>
    /// <param name="packageName">The package name, as <see cref="ListPackagesAsync"/> gave it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The limits of the package, or a refusal.</returns>
    Task<DirectAdminResult<DirectAdminFigures>> GetPackageAsync(string packageName, CancellationToken ct);

    /// <summary>Reads what one account has used.</summary>
    /// <param name="username">The user name of the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The usage, or a refusal.</returns>
    Task<DirectAdminResult<DirectAdminFigures>> GetUsageAsync(string username, CancellationToken ct);

    /// <summary>Creates a user account, or a reseller account when the record says so.</summary>
    /// <param name="user">The account to create.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the reason the panel refused.</returns>
    Task<DirectAdminResult> CreateUserAsync(DirectAdminNewUser user, CancellationToken ct);

    /// <summary>Suspends or unsuspends an account. The call is a state change to a target, not a toggle for the caller.</summary>
    /// <param name="username">The user name of the account.</param>
    /// <param name="suspended"><see langword="true"/> to suspend the account, <see langword="false"/> to unsuspend it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the reason the panel refused.</returns>
    Task<DirectAdminResult> SetSuspendedAsync(string username, bool suspended, CancellationToken ct);

    /// <summary>Deletes an account and its data.</summary>
    /// <param name="username">The user name of the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the reason the panel refused.</returns>
    Task<DirectAdminResult> DeleteUserAsync(string username, CancellationToken ct);

    /// <summary>Moves an account to another package.</summary>
    /// <param name="username">The user name of the account.</param>
    /// <param name="packageName">The package to move to, as the panel names it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the reason the panel refused.</returns>
    Task<DirectAdminResult> ChangePackageAsync(string username, string packageName, CancellationToken ct);

    /// <summary>Sets the password of an account.</summary>
    /// <param name="username">The user name of the account.</param>
    /// <param name="password">The new password. Secret.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the reason the panel refused.</returns>
    Task<DirectAdminResult> ChangePasswordAsync(string username, string password, CancellationToken ct);

    /// <summary>Asks the panel for a one time address that signs in as the account.</summary>
    /// <param name="username">The user name of the account.</param>
    /// <param name="targetPath">The page of the panel the address opens on, already checked, or <see langword="null"/> for the landing page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The absolute address, which is a secret, or a refusal.</returns>
    Task<DirectAdminResult<string>> CreateLoginUrlAsync(string username, string? targetPath, CancellationToken ct);
}
