namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Domain.Enums;

/// <summary>Whether the panel holds an account under a reference, as far as the plugin could find out.</summary>
public enum DirectAdminAccountPresence
{
    /// <summary>The panel lists the account.</summary>
    Present = 1,

    /// <summary>The panel does not list the account.</summary>
    Absent = 2,

    /// <summary>The panel would not say, because the credentials are missing or not allowed to list accounts.</summary>
    Refused = 3,
}
