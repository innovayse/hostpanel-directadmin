using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure.Exceptions;

/// <summary>
/// A call to DirectAdmin ended in a way that leaves the outcome unknown: the panel answered with a server error, or with
/// something that is not its JSON API, or the request itself failed (a refused or dropped connection, a deadline,
/// an answer from another host, an answer over the size limit). The message names the command and the HTTP status or
/// the kind of fault and nothing else: no response body, no address, no credential and no account name.
/// </summary>
public sealed class DirectAdminApiException : Exception
{
    /// <summary>Initializes the exception.</summary>
    /// <param name="command">The panel command that was called, for example <c>CMD_API_SHOW_USERS</c>.</param>
    /// <param name="httpStatus">The HTTP status the panel answered.</param>
    /// <param name="problem">What was wrong with the answer, in words that carry no panel text.</param>
    public DirectAdminApiException(string command, int httpStatus, string problem)
        : base($"DirectAdmin {command} failed with HTTP {httpStatus}: {problem}.")
    {
    }

    /// <summary>Initializes the exception for a request that failed before a usable answer arrived.</summary>
    /// <param name="command">The panel command that was called, for example <c>CMD_API_SHOW_USERS</c>.</param>
    /// <param name="fault">The kind of fault <c>PluginHttp</c> reported.</param>
    public DirectAdminApiException(string command, PluginHttpFault fault)
        : base($"DirectAdmin {command} failed: {Describe(fault)}.")
    {
    }

    /// <summary>Says what a fault means in words that carry no address or panel text.</summary>
    /// <param name="fault">The kind of fault.</param>
    /// <returns>The words.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="fault"/> is not a known fault.</exception>
    private static string Describe(PluginHttpFault fault)
    {
        return fault switch
        {
            PluginHttpFault.TooLarge => "the answer is larger than the limit",
            PluginHttpFault.UnexpectedHost => "the answer came from another host",
            PluginHttpFault.Transport => "the connection was refused or dropped",
            PluginHttpFault.TimedOut => "the panel did not answer before the deadline",
            _ => throw new ArgumentOutOfRangeException(nameof(fault), fault, "Unknown plugin HTTP fault."),
        };
    }
}
