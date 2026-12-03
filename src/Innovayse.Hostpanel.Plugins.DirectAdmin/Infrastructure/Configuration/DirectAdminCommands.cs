namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure.Configuration;

/// <summary>The DirectAdmin API commands the plugin calls. Every one is a <c>CMD_API_*</c> command answered as JSON.</summary>
public static class DirectAdminCommands
{
    /// <summary>Tests the credentials.</summary>
    public const string LoginTest = "CMD_API_LOGIN_TEST";

    /// <summary>Lists the users the credentials own.</summary>
    public const string ShowUsers = "CMD_API_SHOW_USERS";

    /// <summary>Lists the resellers the credentials own.</summary>
    public const string ShowResellers = "CMD_API_SHOW_RESELLERS";

    /// <summary>Creates a reseller.</summary>
    public const string AccountReseller = "CMD_API_ACCOUNT_RESELLER";

    /// <summary>Lists the user packages the credentials may use.</summary>
    public const string ShowPackages = "CMD_API_PACKAGES_USER";

    /// <summary>Reads the configuration of one user.</summary>
    public const string ShowUserConfig = "CMD_API_SHOW_USER_CONFIG";

    /// <summary>Reads the usage of one user.</summary>
    public const string ShowUserUsage = "CMD_API_SHOW_USER_USAGE";

    /// <summary>Creates a user.</summary>
    public const string AccountUser = "CMD_API_ACCOUNT_USER";

    /// <summary>Suspends, unsuspends or deletes the selected users.</summary>
    public const string SelectUsers = "CMD_API_SELECT_USERS";

    /// <summary>Changes a user, here its package.</summary>
    public const string ModifyUser = "CMD_API_MODIFY_USER";

    /// <summary>Sets the password of a user.</summary>
    public const string UserPassword = "CMD_API_USER_PASSWD";

    /// <summary>Creates a login key, here a one time sign in address.</summary>
    public const string LoginKeys = "CMD_API_LOGIN_KEYS";
}
