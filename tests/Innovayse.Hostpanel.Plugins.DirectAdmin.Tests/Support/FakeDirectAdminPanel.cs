using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Web;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests.Support;

/// <summary>
/// The fake DirectAdmin: an HTTP handler that keeps a few accounts in memory and answers the <c>CMD_API_*</c> commands the
/// plugin calls, the way DirectAdmin does. Its suspend command is a toggle, like the real one, so a plugin that repeats
/// it blindly ends in the wrong state. Every request is recorded.
/// </summary>
internal sealed class FakeDirectAdminPanel : HttpMessageHandler
{
    /// <summary>The user the fake accepts.</summary>
    public const string ResellerName = "reseller";

    /// <summary>The login key of <see cref="ResellerName"/>; synthetic.</summary>
    public const string ResellerSecret = "reseller-login-key-4821";

    /// <summary>The key inside the one time sign in address the fake issues; synthetic.</summary>
    public const string OneTimeKey = "one-time-key-7733";

    /// <summary>The one time sign in address the fake issues.</summary>
    public const string LoginUrl = "https://da.example.test:2222/api/login/url?key=" + OneTimeKey;

    /// <summary>The accounts, by user name.</summary>
    private readonly Dictionary<string, FakeAccount> _accounts = new(StringComparer.Ordinal);

    /// <summary>Gets the package names the fake offers.</summary>
    public List<string> Packages { get; } = ["starter", "business"];

    /// <summary>Gets the limits of the packages that differ from the defaults, by package name; a package not listed here has the defaults.</summary>
    public Dictionary<string, FakePackage> PackageLimits { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets or sets the sentence the read of one package is refused with; <see langword="null"/> lets it through.</summary>
    public string? RefusePackageReadWith { get; set; }

    /// <summary>Gets every request received, in order.</summary>
    public List<RecordedRequest> Requests { get; } = [];

    /// <summary>Gets or sets the sentence a create is refused with; <see langword="null"/> lets creates through.</summary>
    public string? RefuseCreateWith { get; set; }

    /// <summary>Gets or sets a value that makes a create apply and then answer an error, the way a lost answer looks.</summary>
    public bool CreateAppliesButFails { get; set; }

    /// <summary>Gets or sets a status every request is answered with before it is looked at; <see langword="null"/> answers normally.</summary>
    public HttpStatusCode? ForcedStatus { get; set; }

    /// <summary>Gets or sets the sentence the login key command is refused with; <see langword="null"/> issues keys normally.</summary>
    public string? RefuseLoginKeyWith { get; set; }

    /// <summary>Gets or sets the address the login key command answers with; <see langword="null"/> answers <see cref="LoginUrl"/>, an empty text answers no address.</summary>
    public string? LoginKeyAddress { get; set; }

    /// <summary>Gets or sets a body every request is answered with before it is looked at; <see langword="null"/> answers normally.</summary>
    public string? ForcedBody { get; set; }

    /// <summary>Gets or sets a value that makes the delete command answer an error without deleting anything.</summary>
    public bool RefuseDelete { get; set; }

    /// <summary>Gets or sets a value that makes a suspend, unsuspend or delete apply and then answer an error, the way a lost answer looks.</summary>
    public bool SelectAppliesButFails { get; set; }

    /// <summary>Gets or sets the sentence the user listing is refused with; <see langword="null"/> lets it through.</summary>
    public string? RefuseListWith { get; set; }

    /// <summary>Gets or sets the sentence the reseller listing is refused with; <see langword="null"/> lets it through.</summary>
    public string? RefuseResellerListWith { get; set; }

    /// <summary>Gets the user names whose configuration read removes the account and fails, as when it is deleted between a listing and the read.</summary>
    public HashSet<string> VanishWhenRead { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets the user names whose configuration read fails while the account stays.</summary>
    public HashSet<string> BrokenConfig { get; } = new(StringComparer.Ordinal);

    /// <summary>Adds an account.</summary>
    /// <param name="username">The user name.</param>
    /// <param name="domain">The primary domain.</param>
    /// <param name="package">The package the account is on.</param>
    /// <param name="suspended">Whether the account starts suspended.</param>
    /// <returns>The account, so a test can adjust it.</returns>
    /// <param name="reseller">Whether the account is a reseller.</param>
    public FakeAccount AddAccount(string username, string domain = "example.test", string package = "starter", bool suspended = false, bool reseller = false)
    {
        var account = new FakeAccount { Domain = domain, Package = package, Suspended = suspended, IsReseller = reseller };
        _accounts[username] = account;
        return account;
    }

    /// <summary>Finds an account.</summary>
    /// <param name="username">The user name.</param>
    /// <returns>The account, or <see langword="null"/> when the fake holds none.</returns>
    public FakeAccount? Find(string username)
    {
        return _accounts.TryGetValue(username, out var account) ? account : null;
    }

    /// <summary>Counts the requests received for a command.</summary>
    /// <param name="command">The command name.</param>
    /// <returns>How many requests came.</returns>
    public int Count(string command)
    {
        return Requests.Count(request => request.Command == command);
    }

    /// <summary>Answers a request and names the request on the answer, as the host's transport does.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The panel's answer.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await AnswerAsync(request, cancellationToken);
        response.RequestMessage = request;
        return response;
    }

    /// <summary>Answers a request from the accounts and records it.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The panel's answer.</returns>
    private async Task<HttpResponseMessage> AnswerAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var uri = request.RequestUri!;
        var form = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var recorded = new RecordedRequest(
            request.Method,
            uri.Scheme,
            uri.Host,
            uri.Port,
            uri.AbsolutePath.TrimStart('/'),
            Decode(uri.Query),
            Decode(form),
            DecodeCredentials(request.Headers.Authorization));
        Requests.Add(recorded);

        if (ForcedStatus is { } status)
        {
            return Reply(status, ForcedBody ?? string.Empty);
        }

        if (ForcedBody is not null)
        {
            return Reply(HttpStatusCode.OK, ForcedBody);
        }

        if (!CredentialsAccepted(recorded.Credentials))
        {
            return Reply(HttpStatusCode.Unauthorized, "Unauthorized");
        }

        return Route(recorded);
    }

    /// <summary>Picks the answer for a command.</summary>
    /// <param name="request">The recorded request.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Route(RecordedRequest request)
    {
        switch (request.Command)
        {
            case "CMD_API_LOGIN_TEST":
                return Ok(("text", "Login OK"));
            case "CMD_API_SHOW_USERS":
                if (RefuseListWith is not null)
                {
                    return Failed("Unable to list users", RefuseListWith);
                }

                return Json(new Dictionary<string, object> { ["list"] = _accounts.Where(pair => !pair.Value.IsReseller).Select(pair => pair.Key).ToArray() });
            case "CMD_API_SHOW_RESELLERS":
                if (RefuseResellerListWith is not null)
                {
                    return Failed("Unable to list resellers", RefuseResellerListWith);
                }

                return Json(new Dictionary<string, object> { ["list"] = _accounts.Where(pair => pair.Value.IsReseller).Select(pair => pair.Key).ToArray() });
            case "CMD_API_PACKAGES_USER":
                return request.Query.TryGetValue("package", out var package) ? ShowPackage(package) : Json(new Dictionary<string, object> { ["list"] = Packages.ToArray() });
            case "CMD_API_SHOW_USER_CONFIG":
                return ShowConfig(request.Query["user"]);
            case "CMD_API_SHOW_USER_USAGE":
                return ShowUsage(request.Query["user"]);
            case "CMD_API_ACCOUNT_USER":
                return Create(request.Form, false);
            case "CMD_API_ACCOUNT_RESELLER":
                return Create(request.Form, true);
            case "CMD_API_SELECT_USERS":
                return Select(request.Form);
            case "CMD_API_MODIFY_USER":
                return ModifyPackage(request.Form);
            case "CMD_API_USER_PASSWD":
                return SetPassword(request.Form);
            case "CMD_API_LOGIN_KEYS":
                return IssueLoginKey(request);
            default:
                return Reply(HttpStatusCode.NotFound, "Not Found");
        }
    }

    /// <summary>Answers the configuration of a user.</summary>
    /// <param name="username">The user name.</param>
    /// <returns>The configuration, or the error DirectAdmin gives for an unknown user.</returns>
    private HttpResponseMessage ShowConfig(string username)
    {
        if (!_accounts.TryGetValue(username, out var account))
        {
            return Failed("Unable to show user", "User does not exist");
        }

        if (VanishWhenRead.Remove(username))
        {
            _accounts.Remove(username);
            return Failed("Unable to show user", "User does not exist");
        }

        if (BrokenConfig.Contains(username))
        {
            return Failed("Unable to show user", "Internal error");
        }

        return Ok(
            ("suspended", account.Suspended ? "yes" : "no"),
            ("domain", account.Domain),
            ("package", account.Package),
            ("quota", account.Quota),
            ("bandwidth", account.Bandwidth),
            ("ip", account.Ip),
            ("nemails", account.Emails),
            ("mysql", account.Databases),
            ("vdomains", account.Domains));
    }

    /// <summary>Answers the limits of one package.</summary>
    /// <param name="name">The package name.</param>
    /// <returns>The limits, or the error DirectAdmin gives for an unknown package.</returns>
    private HttpResponseMessage ShowPackage(string name)
    {
        if (RefusePackageReadWith is not null)
        {
            return Failed("Unable to show package", RefusePackageReadWith);
        }

        if (!Packages.Contains(name))
        {
            return Failed("Unable to show package", "Package does not exist");
        }

        var limits = PackageLimits.GetValueOrDefault(name) ?? new FakePackage();
        return Ok(
            ("name", name),
            ("quota", limits.Quota),
            ("bandwidth", limits.Bandwidth),
            ("nemails", limits.Emails),
            ("mysql", limits.Databases),
            ("vdomains", limits.Domains));
    }

    /// <summary>Answers the usage of a user.</summary>
    /// <param name="username">The user name.</param>
    /// <returns>The usage, or the error DirectAdmin gives for an unknown user.</returns>
    private HttpResponseMessage ShowUsage(string username)
    {
        if (!_accounts.TryGetValue(username, out var account))
        {
            return Failed("Unable to show user", "User does not exist");
        }

        return Ok(
            ("quota", account.QuotaUsed),
            ("bandwidth", account.BandwidthUsed),
            ("nemails", account.EmailsUsed),
            ("mysql", account.DatabasesUsed),
            ("vdomains", account.DomainsUsed));
    }

    /// <summary>Creates a user.</summary>
    /// <param name="form">The form of the create command.</param>
    /// <param name="reseller">Whether the command creates a reseller.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Create(IReadOnlyDictionary<string, string> form, bool reseller)
    {
        var username = form["username"];
        if (CreateAppliesButFails)
        {
            _accounts[username] = NewAccount(form, reseller);
            return Failed("Unable to create user", "Connection lost");
        }

        if (RefuseCreateWith is not null)
        {
            return Failed("Unable to create user", RefuseCreateWith);
        }

        if (_accounts.ContainsKey(username))
        {
            return Failed("Unable to create user", "User already exists");
        }

        _accounts[username] = NewAccount(form, reseller);
        return Ok(("text", "User Created"));
    }

    /// <summary>Builds the account a create command makes.</summary>
    /// <param name="form">The form of the create command.</param>
    /// <param name="reseller">Whether the account is a reseller.</param>
    /// <returns>The account; it holds the address the form named unless the form said <c>assign</c>.</returns>
    private static FakeAccount NewAccount(IReadOnlyDictionary<string, string> form, bool reseller)
    {
        var account = new FakeAccount { Domain = form["domain"], Package = form["package"], Password = form["passwd"], IsReseller = reseller };
        if (form["ip"] != "assign")
        {
            account.Ip = form["ip"];
        }

        return account;
    }

    /// <summary>Suspends, unsuspends (a toggle, like the real command) or deletes the selected user.</summary>
    /// <param name="form">The form of the selection command.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Select(IReadOnlyDictionary<string, string> form)
    {
        var username = form["select0"];
        if (!_accounts.TryGetValue(username, out var account))
        {
            return Failed("Unable to change user", "User does not exist");
        }

        if (form.ContainsKey("delete"))
        {
            if (RefuseDelete)
            {
                return Failed("Unable to delete user", "Deleting is not allowed");
            }

            _accounts.Remove(username);
            return SelectAppliesButFails ? Failed("Unable to delete user", "Connection lost") : Ok(("text", "Users deleted"));
        }

        account.Suspended = !account.Suspended;
        return SelectAppliesButFails ? Failed("Unable to change user", "Connection lost") : Ok(("text", "Users suspended or unsuspended"));
    }

    /// <summary>Moves a user to another package.</summary>
    /// <param name="form">The form of the modify command.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage ModifyPackage(IReadOnlyDictionary<string, string> form)
    {
        if (!_accounts.TryGetValue(form["user"], out var account))
        {
            return Failed("Unable to modify user", "User does not exist");
        }

        account.Package = form["package"];
        return Ok(("text", "Package changed"));
    }

    /// <summary>Sets a password; a password named <c>weak</c> is refused by the fake's policy.</summary>
    /// <param name="form">The form of the password command.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage SetPassword(IReadOnlyDictionary<string, string> form)
    {
        if (!_accounts.TryGetValue(form["username"], out var account))
        {
            return Failed("Unable to change password", "User does not exist");
        }

        if (form["passwd"] == "weak")
        {
            return Failed("Unable to change password", "The password is too weak");
        }

        account.Password = form["passwd"];
        return Ok(("text", "Password changed"));
    }

    /// <summary>Issues a one time sign in address; the real panel allows it only for the user the request acts as.</summary>
    /// <param name="request">The recorded request.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage IssueLoginKey(RecordedRequest request)
    {
        var user = request.Credentials.Split(':')[0];
        var parts = user.Split('|');
        if (parts.Length != 2 || !_accounts.ContainsKey(parts[1]))
        {
            return Failed("Unable to create the key", "User does not exist");
        }

        if (RefuseLoginKeyWith is not null)
        {
            return Failed("Unable to create the key", RefuseLoginKeyWith);
        }

        return LoginKeyAddress is { Length: 0 } ? Ok() : Ok(("url", LoginKeyAddress ?? LoginUrl));
    }

    /// <summary>Tells whether a decoded credential is the reseller's, signing in as itself or acting as another user.</summary>
    /// <param name="credentials">The decoded <c>user:secret</c>.</param>
    /// <returns><see langword="true"/> when the panel accepts it.</returns>
    private static bool CredentialsAccepted(string credentials)
    {
        var separator = credentials.IndexOf(':');
        if (separator < 0)
        {
            return false;
        }

        var user = credentials[..separator];
        var secret = credentials[(separator + 1)..];
        return secret == ResellerSecret && (user == ResellerName || user.StartsWith(ResellerName + "|", StringComparison.Ordinal));
    }

    /// <summary>Decodes a query string or a form body.</summary>
    /// <param name="text">The encoded text.</param>
    /// <returns>The arguments.</returns>
    private static Dictionary<string, string> Decode(string text)
    {
        var parsed = HttpUtility.ParseQueryString(text);
        return parsed.AllKeys.Where(key => key is not null).ToDictionary(key => key!, key => parsed[key] ?? string.Empty);
    }

    /// <summary>Decodes a basic authentication header.</summary>
    /// <param name="header">The header, or <see langword="null"/>.</param>
    /// <returns>The <c>user:secret</c> text, or an empty text.</returns>
    private static string DecodeCredentials(AuthenticationHeaderValue? header)
    {
        return header?.Scheme == "Basic" && header.Parameter is not null
            ? Encoding.UTF8.GetString(Convert.FromBase64String(header.Parameter))
            : string.Empty;
    }

    /// <summary>Builds an answer with no error.</summary>
    /// <param name="members">The members of the answer.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage Ok(params (string Name, string Value)[] members)
    {
        var body = new Dictionary<string, object> { ["error"] = "0" };
        foreach (var (name, value) in members)
        {
            body[name] = value;
        }

        return Json(body);
    }

    /// <summary>Builds an answer with an error.</summary>
    /// <param name="text">The short sentence.</param>
    /// <param name="details">The long sentence.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage Failed(string text, string details)
    {
        return Json(new Dictionary<string, object> { ["error"] = "1", ["text"] = text, ["details"] = details });
    }

    /// <summary>Builds a JSON answer.</summary>
    /// <param name="body">The members.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage Json(Dictionary<string, object> body)
    {
        return Reply(HttpStatusCode.OK, JsonSerializer.Serialize(body));
    }

    /// <summary>Builds an answer with a status and a body.</summary>
    /// <param name="status">The status.</param>
    /// <param name="body">The body.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage Reply(HttpStatusCode status, string body)
    {
        return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }
}
