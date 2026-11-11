namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure.Exceptions;

/// <summary>
/// A call to DirectAdmin ended in a way that leaves the outcome unknown: the panel answered with a server error, or with
/// something that is not its JSON API. The message names the command and the HTTP status and nothing else: no response
/// body, no address, no credential and no account name.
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
        Command = command;
        HttpStatus = httpStatus;
    }

    /// <summary>Gets the panel command that was called.</summary>
    public string Command { get; }

    /// <summary>Gets the HTTP status the panel answered.</summary>
    public int HttpStatus { get; }
}
