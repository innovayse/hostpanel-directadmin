using System.Text;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

/// <summary>Everything DirectAdmin needs to create a user account. The password is a secret and prints masked.</summary>
/// <param name="Username">The new user name; already checked by <see cref="DirectAdminUsernames"/>.</param>
/// <param name="Password">The initial password. Secret.</param>
/// <param name="Email">The contact address of the account.</param>
/// <param name="Domain">The primary domain of the account.</param>
/// <param name="PackageName">The package to create the account on, as DirectAdmin names it.</param>
public sealed record DirectAdminNewUser(string Username, string Password, string Email, string Domain, string PackageName)
{
    /// <summary>The text printed in place of the password.</summary>
    private const string Mask = "***";

    /// <summary>Prints the record without its password, so the generated <c>ToString</c> never reveals it.</summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Username = ").Append(Username);
        builder.Append(", Password = ").Append(Mask);
        builder.Append(", Email = ").Append(Email);
        builder.Append(", Domain = ").Append(Domain);
        builder.Append(", PackageName = ").Append(PackageName);
        return true;
    }
}
