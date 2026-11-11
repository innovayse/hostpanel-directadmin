namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;

/// <summary>One request the plugin sent to the fake DirectAdmin, captured for assertions.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Scheme">The scheme of the address, <c>https</c> or <c>http</c>.</param>
/// <param name="Host">The host the request was addressed to.</param>
/// <param name="Port">The port the request was addressed to.</param>
/// <param name="Command">The command name, the path without its leading slash.</param>
/// <param name="Query">The query arguments, names and values decoded.</param>
/// <param name="Form">The form body arguments, names and values decoded; empty when there was no form.</param>
/// <param name="Credentials">The decoded basic authentication value, <c>user:secret</c>; empty when the request carried none.</param>
internal sealed record RecordedRequest(
    HttpMethod Method,
    string Scheme,
    string Host,
    int Port,
    string Command,
    IReadOnlyDictionary<string, string> Query,
    IReadOnlyDictionary<string, string> Form,
    string Credentials);
