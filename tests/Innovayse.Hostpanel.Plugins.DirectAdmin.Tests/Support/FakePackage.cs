namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;

/// <summary>The limits the fake DirectAdmin reports for one package; each is a number or <c>unlimited</c>, as the panel writes it.</summary>
internal sealed class FakePackage
{
    /// <summary>Gets or sets the disk quota in megabytes.</summary>
    public string Quota { get; set; } = "500";

    /// <summary>Gets or sets the traffic quota in megabytes.</summary>
    public string Bandwidth { get; set; } = "unlimited";

    /// <summary>Gets or sets the mailboxes allowed.</summary>
    public string Emails { get; set; } = "25";

    /// <summary>Gets or sets the databases allowed.</summary>
    public string Databases { get; set; } = "unlimited";

    /// <summary>Gets or sets the virtual domains allowed.</summary>
    public string Domains { get; set; } = "10";
}
