namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure.Configuration;

/// <summary>The names and fixed values of the fields DirectAdmin commands take and answer with.</summary>
public static class DirectAdminFields
{
    /// <summary>The query argument that makes a command answer JSON.</summary>
    public const string Json = "json";

    /// <summary>The value that switches a flag on.</summary>
    public const string Yes = "yes";

    /// <summary>The value that switches a flag off.</summary>
    public const string No = "no";

    /// <summary>The user a command acts on.</summary>
    public const string User = "user";

    /// <summary>The user name in commands that call it so.</summary>
    public const string Username = "username";

    /// <summary>The action argument of a command that has several.</summary>
    public const string Action = "action";

    /// <summary>The password argument.</summary>
    public const string Password = "passwd";

    /// <summary>The confirmation of the password argument.</summary>
    public const string PasswordConfirmation = "passwd2";

    /// <summary>The e-mail address of a new user.</summary>
    public const string Email = "email";

    /// <summary>The domain of a new user.</summary>
    public const string Domain = "domain";

    /// <summary>The package argument.</summary>
    public const string Package = "package";

    /// <summary>The address a new user is given (<c>assign</c> lets the panel pick one), and the configuration member that holds the address an account was given.</summary>
    public const string Ip = "ip";

    /// <summary>The value of <see cref="Ip"/> that lets the panel pick a free address.</summary>
    public const string IpAssign = "assign";

    /// <summary>The flag that stops the panel mailing the new user.</summary>
    public const string Notify = "notify";

    /// <summary>The submit marker of the create command.</summary>
    public const string Add = "add";

    /// <summary>The value of <see cref="Add"/> the panel expects.</summary>
    public const string AddSubmit = "Submit";

    /// <summary>The value of <see cref="Action"/> that creates a user.</summary>
    public const string ActionCreate = "create";

    /// <summary>The value of <see cref="Action"/> that changes the package.</summary>
    public const string ActionPackage = "package";

    /// <summary>The argument that suspends or unsuspends the selected users.</summary>
    public const string Suspend = "suspend";

    /// <summary>The value of <see cref="Suspend"/> that suspends.</summary>
    public const string SuspendValue = "Suspend";

    /// <summary>The value of <see cref="Suspend"/> that unsuspends.</summary>
    public const string UnsuspendValue = "Unsuspend";

    /// <summary>The argument that deletes the selected users.</summary>
    public const string Delete = "delete";

    /// <summary>The confirmation a delete needs.</summary>
    public const string Confirmed = "confirmed";

    /// <summary>The value of <see cref="Confirmed"/> the panel expects.</summary>
    public const string ConfirmedValue = "Confirm";

    /// <summary>The first selected user of a selection command.</summary>
    public const string Select0 = "select0";

    /// <summary>The page a selection command returns to; the panel requires it.</summary>
    public const string Location = "location";

    /// <summary>The value of <see cref="Location"/> for the user selection.</summary>
    public const string LocationSelectUsers = "CMD_SELECT_USERS";

    /// <summary>The name of a login key.</summary>
    public const string KeyName = "keyname";

    /// <summary>The secret of a login key.</summary>
    public const string Key = "key";

    /// <summary>The confirmation of the secret of a login key.</summary>
    public const string KeyConfirmation = "key2";

    /// <summary>The kind of a login key.</summary>
    public const string KeyType = "type";

    /// <summary>The kind of login key that is a sign in address usable once.</summary>
    public const string KeyTypeOneTimeUrl = "one_time_url";

    /// <summary>How long a login key lasts.</summary>
    public const string Expiry = "expiry";

    /// <summary>How long a one time sign in address stays valid: five minutes.</summary>
    public const string ExpiryFiveMinutes = "5m";

    /// <summary>Where a login key sends the user after signing in.</summary>
    public const string RedirectUrl = "redirect-url";

    /// <summary>The panel's root page, where a one time sign in address lands.</summary>
    public const string RedirectRoot = "/";

    /// <summary>The answer member that is not zero when the panel refused.</summary>
    public const string Error = "error";

    /// <summary>The answer member that holds the panel's short sentence.</summary>
    public const string Text = "text";

    /// <summary>The answer member that holds the panel's detailed sentence.</summary>
    public const string Details = "details";

    /// <summary>The answer member that holds a list of names.</summary>
    public const string List = "list";

    /// <summary>The answer member that holds a sign in address.</summary>
    public const string Url = "url";

    /// <summary>The configuration member that says whether the user is suspended.</summary>
    public const string Suspended = "suspended";

    /// <summary>The configuration and package member that holds the disk quota, and the usage member that holds the disk used (megabytes).</summary>
    public const string Quota = "quota";

    /// <summary>The configuration and package member that holds the traffic quota, and the usage member that holds the traffic used (megabytes).</summary>
    public const string Bandwidth = "bandwidth";

    /// <summary>The configuration and package member that holds the number of mailboxes allowed, and the usage member that holds the number in use.</summary>
    public const string Emails = "nemails";

    /// <summary>The configuration and package member that holds the number of databases allowed, and the usage member that holds the number in use.</summary>
    public const string Databases = "mysql";

    /// <summary>The configuration and package member that holds the number of virtual domains allowed, and the usage member that holds the number in use.</summary>
    public const string VirtualDomains = "vdomains";

    /// <summary>The answer member that means "no error".</summary>
    public const string NoError = "0";
}
