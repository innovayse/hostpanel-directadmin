using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

/// <summary>How DirectAdmin answered a command that returns nothing: it did it, or it refused for a reason.</summary>
/// <param name="Refusal">Why the panel refused, or <see langword="null"/> when it accepted the command.</param>
public sealed record DirectAdminResult(PanelRefusalReason? Refusal)
{
    /// <summary>Gets a value telling whether the panel accepted the command.</summary>
    public bool IsAccepted => Refusal is null;

    /// <summary>Builds the answer for an accepted command.</summary>
    /// <returns>A result without a refusal.</returns>
    public static DirectAdminResult Accept()
    {
        return new DirectAdminResult((PanelRefusalReason?)null);
    }

    /// <summary>Builds the answer for a refused command.</summary>
    /// <param name="reason">Why the panel refused.</param>
    /// <returns>A result carrying the reason.</returns>
    public static DirectAdminResult Refuse(PanelRefusalReason reason)
    {
        return new DirectAdminResult(reason);
    }
}
