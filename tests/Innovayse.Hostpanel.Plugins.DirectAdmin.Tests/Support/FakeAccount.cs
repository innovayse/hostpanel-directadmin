namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;

/// <summary>One account held by the fake DirectAdmin.</summary>
internal sealed class FakeAccount
{
    /// <summary>Gets or sets the primary domain of the account.</summary>
    public string Domain { get; set; } = "example.test";

    /// <summary>Gets or sets the package the account is on.</summary>
    public string Package { get; set; } = "starter";

    /// <summary>Gets or sets a value telling whether the account is suspended.</summary>
    public bool Suspended { get; set; }

    /// <summary>Gets or sets the password last set for the account.</summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>Gets or sets the disk quota in megabytes as DirectAdmin reports it, a number or <c>unlimited</c>.</summary>
    public string Quota { get; set; } = "500";

    /// <summary>Gets or sets the traffic quota in megabytes as DirectAdmin reports it, a number or <c>unlimited</c>.</summary>
    public string Bandwidth { get; set; } = "unlimited";

    /// <summary>Gets or sets the disk used in megabytes.</summary>
    public string QuotaUsed { get; set; } = "12.50";

    /// <summary>Gets or sets the traffic used in megabytes.</summary>
    public string BandwidthUsed { get; set; } = "3";
}
