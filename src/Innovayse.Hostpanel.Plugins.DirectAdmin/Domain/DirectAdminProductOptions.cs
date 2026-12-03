using System.Net;
using System.Net.Sockets;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

/// <summary>The per product options the plugin reads from <c>PanelCreateAccountContext.ProductOptions</c>.</summary>
public static class DirectAdminProductOptions
{
    /// <summary>
    /// The option that names the address a new account is given, an IPv4 or IPv6 address of the server, or <c>assign</c> (the
    /// default) to let the panel pick a free one.
    /// </summary>
    public const string Ip = "ip";

    /// <summary>The value of <see cref="Ip"/> that lets the panel pick, the same as leaving the option out.</summary>
    private const string Assign = "assign";

    /// <summary>Reads the address option of a create.</summary>
    /// <param name="options">The product options, or <see langword="null"/> when the product has none.</param>
    /// <param name="address">The canonical address, or <see langword="null"/> when the panel is to pick one.</param>
    /// <returns><see langword="false"/> when the option is set to something that is neither <c>assign</c> nor an IP address.</returns>
    public static bool TryReadAddress(IReadOnlyDictionary<string, string>? options, out string? address)
    {
        address = null;
        if (options is null || !options.TryGetValue(Ip, out var value) || string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        var text = value.Trim();
        if (string.Equals(text, Assign, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // IPAddress.TryParse also accepts short forms such as "1" or "127.1"; only a full address is a server address.
        if (!IPAddress.TryParse(text, out var parsed)
            || parsed.AddressFamily is not (AddressFamily.InterNetwork or AddressFamily.InterNetworkV6)
            || (parsed.AddressFamily == AddressFamily.InterNetworkV6 && parsed.ScopeId != 0)
            || (parsed.AddressFamily == AddressFamily.InterNetwork && text.Count(character => character == '.') != 3))
        {
            return false;
        }

        address = parsed.ToString();
        return true;
    }
}
