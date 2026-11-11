namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

/// <summary>The rule for a DirectAdmin user name, checked before any request so an unusable name never reaches the panel.</summary>
public static class DirectAdminUsernames
{
    /// <summary>The most characters a DirectAdmin user name may have.</summary>
    public const int MaxLength = 16;

    /// <summary>Tells whether a name is one DirectAdmin can accept: lower case letters and digits, starting with a letter.</summary>
    /// <param name="username">The name the host chose, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the name is 1 to <see cref="MaxLength"/> characters and follows the pattern.</returns>
    public static bool IsValid(string? username)
    {
        if (string.IsNullOrEmpty(username) || username.Length > MaxLength)
        {
            return false;
        }

        if (username[0] is not (>= 'a' and <= 'z'))
        {
            return false;
        }

        foreach (var character in username)
        {
            if (character is not ((>= 'a' and <= 'z') or (>= '0' and <= '9')))
            {
                return false;
            }
        }

        return true;
    }
}
