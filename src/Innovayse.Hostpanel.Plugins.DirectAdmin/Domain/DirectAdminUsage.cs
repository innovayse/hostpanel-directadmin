namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

/// <summary>The resources one DirectAdmin account has used.</summary>
/// <param name="DiskUsedBytes">The disk space used in bytes, or <see langword="null"/> when not reported.</param>
/// <param name="BandwidthUsedBytes">The traffic used in the current period in bytes, or <see langword="null"/> when not reported.</param>
public sealed record DirectAdminUsage(long? DiskUsedBytes, long? BandwidthUsedBytes);
