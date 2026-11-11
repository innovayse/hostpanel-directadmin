namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

/// <summary>What DirectAdmin holds for one user account, as far as the plugin needs it.</summary>
/// <param name="Username">The DirectAdmin user name, which is also the provisioning reference.</param>
/// <param name="Domain">The primary domain of the account, or <see langword="null"/> when the panel does not say.</param>
/// <param name="PackageName">The package the account is on, or <see langword="null"/> when the panel does not say.</param>
/// <param name="Suspended"><see langword="true"/> when the account is suspended.</param>
/// <param name="DiskLimitBytes">The disk quota in bytes, or <see langword="null"/> when unlimited or not reported.</param>
/// <param name="BandwidthLimitBytes">The traffic quota of the period in bytes, or <see langword="null"/> when unlimited or not reported.</param>
public sealed record DirectAdminUser(
    string Username,
    string? Domain,
    string? PackageName,
    bool Suspended,
    long? DiskLimitBytes,
    long? BandwidthLimitBytes);
