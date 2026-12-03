namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Domain.Enums;

/// <summary>What kind of account the panel holds under a user name.</summary>
public enum DirectAdminAccountKind
{
    /// <summary>The panel holds no account of that name.</summary>
    None = 0,

    /// <summary>An ordinary user account.</summary>
    User = 1,

    /// <summary>A reseller account.</summary>
    Reseller = 2,
}
