namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Domain;

/// <summary>The rule for a page of the panel the host asks a single sign on link to open on.</summary>
public static class DirectAdminPaths
{
    /// <summary>The longest path the plugin forwards, in characters.</summary>
    public const int MaxLength = 256;

    /// <summary>The character a path starts with and its segments are separated by.</summary>
    private const char Separator = '/';

    /// <summary>
    /// Tells whether a path may be handed to the panel as the page to open. The panel redirects to it after the sign in, so
    /// only a plain path on the panel itself is accepted: it starts with a slash, holds letters, digits, dots, hyphens,
    /// underscores and tildes between slashes, and has no empty or dot-only segment (so the bare root is not a target either: the landing page is the default). That leaves no way to name another host, a
    /// scheme, a query, a fragment or a parent directory.
    /// </summary>
    /// <param name="path">The path the host asked for, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the path may be used.</returns>
    public static bool IsAccepted(string? path)
    {
        if (string.IsNullOrEmpty(path) || path.Length > MaxLength || path[0] != Separator)
        {
            return false;
        }

        foreach (var segment in path[1..].Split(Separator))
        {
            // An empty segment (a double or a trailing slash) and a dot-only segment (a parent directory) are refused.
            if (segment.Length == 0 || segment.All(character => character == '.'))
            {
                return false;
            }

            foreach (var character in segment)
            {
                var allowed = character is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '.' or '-' or '_' or '~';
                if (!allowed)
                {
                    return false;
                }
            }
        }

        return true;
    }
}
