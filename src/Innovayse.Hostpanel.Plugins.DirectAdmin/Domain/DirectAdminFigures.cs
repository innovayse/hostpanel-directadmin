namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

/// <summary>
/// The resource figures DirectAdmin reports for an account or a package. The same five names mean the allowed amount when
/// read from a configuration or a package, and the amount used when read from a usage report, so one record carries both.
/// Every figure is <see langword="null"/> when the panel does not report it or reports it as unlimited.
/// </summary>
/// <param name="DiskBytes">The disk space in bytes.</param>
/// <param name="BandwidthBytes">The traffic of the period in bytes.</param>
/// <param name="Mailboxes">The number of mailboxes.</param>
/// <param name="Databases">The number of databases.</param>
/// <param name="Domains">The number of virtual domains.</param>
public sealed record DirectAdminFigures(
    long? DiskBytes,
    long? BandwidthBytes,
    int? Mailboxes,
    int? Databases,
    int? Domains);
