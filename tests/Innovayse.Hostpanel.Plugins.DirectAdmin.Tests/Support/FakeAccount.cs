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

    /// <summary>Gets or sets a value telling whether the account is a reseller.</summary>
    public bool IsReseller { get; set; }

    /// <summary>Gets or sets the password last set for the account.</summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>Gets or sets the disk quota in megabytes as DirectAdmin reports it, a number or <c>unlimited</c>.</summary>
    public string Quota { get; set; } = "500";

    /// <summary>Gets or sets the traffic quota in megabytes as DirectAdmin reports it, a number or <c>unlimited</c>.</summary>
    public string Bandwidth { get; set; } = "unlimited";

    /// <summary>Gets or sets the address the panel assigned to the account.</summary>
    public string Ip { get; set; } = "192.0.2.20";

    /// <summary>Gets or sets the mailboxes allowed as DirectAdmin reports them, a number or <c>unlimited</c>.</summary>
    public string Emails { get; set; } = "25";

    /// <summary>Gets or sets the databases allowed as DirectAdmin reports them, a number or <c>unlimited</c>.</summary>
    public string Databases { get; set; } = "unlimited";

    /// <summary>Gets or sets the virtual domains allowed as DirectAdmin reports them, a number or <c>unlimited</c>.</summary>
    public string Domains { get; set; } = "10";

    /// <summary>Gets or sets the mailboxes in use.</summary>
    public string EmailsUsed { get; set; } = "3";

    /// <summary>Gets or sets the databases in use.</summary>
    public string DatabasesUsed { get; set; } = "1";

    /// <summary>Gets or sets the virtual domains in use.</summary>
    public string DomainsUsed { get; set; } = "2";

    /// <summary>Gets or sets the disk used in megabytes.</summary>
    public string QuotaUsed { get; set; } = "12.50";

    /// <summary>Gets or sets the traffic used in megabytes.</summary>
    public string BandwidthUsed { get; set; } = "3";
}
