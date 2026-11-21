namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

/// <summary>What DirectAdmin holds for one user account, as far as the plugin needs it.</summary>
/// <param name="Domain">The primary domain of the account, or <see langword="null"/> when the panel does not say.</param>
/// <param name="PackageName">The package the account is on, or <see langword="null"/> when the panel does not say.</param>
/// <param name="Suspended"><see langword="true"/> when the account is suspended.</param>
/// <param name="IpAddress">The address the panel assigned to the account, or <see langword="null"/> when the panel does not say.</param>
/// <param name="Limits">The amounts the account is allowed; a figure is <see langword="null"/> when unlimited or not reported.</param>
public sealed record DirectAdminUser(
    string? Domain,
    string? PackageName,
    bool Suspended,
    string? IpAddress,
    DirectAdminFigures Limits);
