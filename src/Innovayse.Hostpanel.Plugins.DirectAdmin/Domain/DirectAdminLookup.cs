using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

/// <summary>The outcome of looking one account up on the panel: present with its configuration, absent, or not answered.</summary>
/// <param name="Presence">Whether the panel holds the account.</param>
/// <param name="User">The account's configuration when it is <see cref="DirectAdminAccountPresence.Present"/>, otherwise <see langword="null"/>.</param>
/// <param name="Reason">Why the panel would not say when the presence is <see cref="DirectAdminAccountPresence.Refused"/>, otherwise <see langword="null"/>.</param>
public sealed record DirectAdminLookup(DirectAdminAccountPresence Presence, DirectAdminUser? User, PanelRefusalReason? Reason)
{
    /// <summary>Gets the answer for an account the panel does not hold.</summary>
    public static DirectAdminLookup Absent { get; } = new(DirectAdminAccountPresence.Absent, null, null);

    /// <summary>Builds the answer for an account the panel holds.</summary>
    /// <param name="user">The account's configuration.</param>
    /// <returns>The lookup.</returns>
    public static DirectAdminLookup Present(DirectAdminUser user)
    {
        return new DirectAdminLookup(DirectAdminAccountPresence.Present, user, null);
    }

    /// <summary>Builds the answer for a panel that would not say.</summary>
    /// <param name="reason">Why it would not.</param>
    /// <returns>The lookup.</returns>
    public static DirectAdminLookup Refused(PanelRefusalReason reason)
    {
        return new DirectAdminLookup(DirectAdminAccountPresence.Refused, null, reason);
    }
}
