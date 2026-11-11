using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

/// <summary>
/// Turns the sentences DirectAdmin gives for a refused command into a <see cref="PanelRefusalReason"/>. The sentences are
/// read here and nowhere else, and are never passed on: the host shows its own text for the reason.
/// </summary>
public static class DirectAdminRefusals
{
    /// <summary>
    /// The shortest caller value that is removed from a sentence. A shorter one (a user named <c>a</c>) would cut a marker
    /// word apart (<c>password</c> becoming <c>p ssword</c>) far more often than it would hide anything.
    /// </summary>
    public const int MinMaskedLength = 4;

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

    /// <summary>
    /// Picks the reason that fits the panel's sentences best. The short sentence decides; the long one, which carries the
    /// specifics, is read only when the short one matches nothing. The values the caller sent are removed from both first,
    /// because a domain or a package name can contain a word that means something else (<c>limit-hosting.test</c>).
    /// </summary>
    /// <param name="text">The panel's short sentence, or <see langword="null"/>.</param>
    /// <param name="details">The panel's long sentence, or <see langword="null"/>.</param>
    /// <param name="callerInputs">The values the caller sent in the command (user name, domain, package, e-mail address, password); values shorter than <see cref="MinMaskedLength"/> characters are ignored.</param>
    /// <returns>The first reason whose words occur in the short sentence, else in the long one, ignoring case, or <see cref="PanelRefusalReason.Other"/>.</returns>
    public static PanelRefusalReason Classify(string? text, string? details, IEnumerable<string> callerInputs)
    {
        var inputs = callerInputs.Where(value => value.Length >= MinMaskedLength).ToList();
        return Match(Mask(text, inputs)) ?? Match(Mask(details, inputs)) ?? PanelRefusalReason.Other;
    }

    /// <summary>Removes the caller's own values from a sentence.</summary>
    /// <param name="sentence">The panel's sentence, or <see langword="null"/>.</param>
    /// <param name="inputs">The non-empty values to remove.</param>
    /// <returns>The sentence with every occurrence of every value replaced by a space, or an empty text.</returns>
    private static string Mask(string? sentence, IReadOnlyList<string> inputs)
    {
        var masked = sentence ?? string.Empty;
        foreach (var input in inputs)
        {
            masked = masked.Replace(input, " ", StringComparison.OrdinalIgnoreCase);
        }

        return masked;
    }

    /// <summary>Finds the first reason whose words occur in a sentence.</summary>
    /// <param name="sentence">The masked sentence.</param>
    /// <returns>The reason, or <see langword="null"/> when no rule matches.</returns>
    private static PanelRefusalReason? Match(string sentence)
    {
        foreach (var (reason, markers) in Rules)
        {
            foreach (var marker in markers)
            {
                if (sentence.Contains(marker, StringComparison.OrdinalIgnoreCase))
                {
                    return reason;
                }
            }
        }

        return null;
    }
}
