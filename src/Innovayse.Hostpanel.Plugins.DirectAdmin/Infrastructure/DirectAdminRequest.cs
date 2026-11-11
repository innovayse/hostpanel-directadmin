namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Infrastructure;

/// <summary>One command to send to DirectAdmin.</summary>
/// <param name="Method">GET for a read, POST for a change.</param>
/// <param name="Command">The command name, such as <c>CMD_API_SHOW_USERS</c>.</param>
/// <param name="Arguments">The arguments: in the address for a GET, in the form body for a POST.</param>
/// <param name="CallerInputs">The values among the arguments that come from the caller (user name, domain, package, e-mail address, password), as opposed to fixed protocol words; they are removed from a refusal sentence before it is classified.</param>
/// <param name="ActAs">The user the request acts as, or <see langword="null"/> for the endpoint's own user.</param>
internal sealed record DirectAdminRequest(
    HttpMethod Method,
    string Command,
    IReadOnlyList<KeyValuePair<string, string>> Arguments,
    IReadOnlyList<string> CallerInputs,
    string? ActAs = null);
