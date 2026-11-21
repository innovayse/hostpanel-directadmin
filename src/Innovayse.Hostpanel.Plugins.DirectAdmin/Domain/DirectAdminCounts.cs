using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

/// <summary>Converts the counts DirectAdmin reports (mailboxes, databases, domains), whole numbers or <c>unlimited</c>.</summary>
public static class DirectAdminCounts
{
    /// <summary>Converts a count DirectAdmin reported to a number.</summary>
    /// <param name="count">The text of the count, such as <c>25</c>; <c>unlimited</c>, an empty text, junk, a fraction, a sign or a number that does not fit are no count.</param>
    /// <returns>The count, or <see langword="null"/> when the text holds no usable count (an account without a limit has none).</returns>
    public static int? ToCount(string? count)
    {
        var parsed = int.TryParse(count, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out var value);
        return parsed ? value : null;
    }
}
