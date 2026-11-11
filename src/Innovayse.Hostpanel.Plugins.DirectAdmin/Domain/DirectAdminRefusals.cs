using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

/// <summary>
/// Turns the sentence DirectAdmin gives for a refused command into a <see cref="PanelRefusalReason"/>. The sentence is
/// read here and nowhere else, and is never passed on: the host shows its own text for the reason.
/// </summary>
public static class DirectAdminRefusals
{
    /// <summary>
    /// The words that identify each reason, tested in this order, so the more specific cause wins. The words are an
    /// assumption about DirectAdmin's English messages (see the README) and a text matching none is <see cref="PanelRefusalReason.Other"/>.
    /// </summary>
    private static readonly (PanelRefusalReason Reason, string[] Markers)[] Rules =
    [
        (PanelRefusalReason.AccessDenied, new[] { "permission", "not allowed", "not authorized", "unauthorized", "access denied" }),
        (PanelRefusalReason.LimitReached, new[] { "limit", "maximum", "exceed", "not enough" }),
        (PanelRefusalReason.PasswordRejected, new[] { "password" }),
        (PanelRefusalReason.PackageUnknown, new[] { "package" }),
        (PanelRefusalReason.UsernameInvalid, new[] { "username", "user name", "user already exists" }),
        (PanelRefusalReason.DomainInvalid, new[] { "domain" }),
    ];

    /// <summary>Picks the reason that fits a panel sentence best.</summary>
    /// <param name="panelText">The panel's own text for the refusal, possibly with its details appended; may be <see langword="null"/>.</param>
    /// <returns>The first reason whose words occur in the text, ignoring case, or <see cref="PanelRefusalReason.Other"/>.</returns>
    public static PanelRefusalReason Classify(string? panelText)
    {
        if (string.IsNullOrWhiteSpace(panelText))
        {
            return PanelRefusalReason.Other;
        }

        foreach (var (reason, markers) in Rules)
        {
            foreach (var marker in markers)
            {
                if (panelText.Contains(marker, StringComparison.OrdinalIgnoreCase))
                {
                    return reason;
                }
            }
        }

        return PanelRefusalReason.Other;
    }
}
