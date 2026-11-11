using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

/// <summary>Converts the sizes DirectAdmin reports, decimal numbers of megabytes, into bytes, the unit of the host.</summary>
public static class DirectAdminMegabytes
{
    /// <summary>The number of bytes in one megabyte as DirectAdmin counts them (1024 * 1024).</summary>
    public const long BytesPerMegabyte = 1_048_576;

    /// <summary>Converts a figure DirectAdmin reported to whole bytes.</summary>
    /// <param name="megabytes">The text of the figure, such as <c>12.50</c>; <c>unlimited</c>, an empty text or a negative number are no figure.</param>
    /// <returns>The size in bytes, or <see langword="null"/> when the text holds no usable figure (an account without a limit has none).</returns>
    public static long? ToBytes(string? megabytes)
    {
        if (!decimal.TryParse(megabytes, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) || value < 0)
        {
            return null;
        }

        if (value > long.MaxValue / BytesPerMegabyte)
        {
            return null;
        }

        return decimal.ToInt64(decimal.Truncate(value * BytesPerMegabyte));
    }
}
