# Hostpanel DirectAdmin plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

A provisioning plugin for [Hostpanel](https://github.com/innovayse/hostpanel) that runs hosting accounts on a DirectAdmin
server. It is owned and published by Innovayse. It is an external plugin: a separate .NET class library that references only
the published `Hostpanel.Sdk` package and implements `IProvisioningPanelPlugin`, `IProvisioningPanelLoginPlugin` and
`IProvisioningPanelPackagesPlugin`.

- Plugin id: `directadmin`, type `Provisioning`, capabilities `provisioningPanel`, `provisioningPanelLogin` and `provisioningPanelPackages`, server module `directadmin`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.11.0** from nuget.org, pinned in `Directory.Packages.props`.
- Host: Hostpanel 0.9.0 or later, the first release that ships Hostpanel.Sdk 3.11.0, whose `PanelServerAddress` the plugin calls.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

One plugin instance serves every DirectAdmin server. The host sends the server with each call, and the plugin keeps no state.
The provisioning reference of an account is its DirectAdmin user name, which the host chooses before the first create.

| Host operation | DirectAdmin command | Notes |
|---|---|---|
| Create account | `CMD_API_ACCOUNT_USER` | The user name is checked first (lower case letters and digits, starting with a letter, 16 at most). A user name the panel already holds is answered `AlreadyApplied` with its domain. The package must be in `CMD_API_PACKAGES_USER`. The panel picks the IP address (`ip=assign`) and sends no mail (`notify=no`). A client without an e-mail address is refused as `Other` before any request: DirectAdmin requires a contact address and the plugin does not invent one. A reseller level create is refused as `Other` before any request and never creates a user in its place. If the create answers an error but the account exists afterwards, the answer is `AlreadyApplied`. |
| Suspend, unsuspend | `CMD_API_SELECT_USERS` | The command toggles, so the plugin reads the account's `suspended` flag first and sends the command only when the state differs. |
| Terminate | `CMD_API_SELECT_USERS` with `delete=yes` | An account that is gone is `AlreadyApplied`. A refused delete of an account that is still there is `Refused`. |
| Change package | `CMD_API_MODIFY_USER` | The package must be in `CMD_API_PACKAGES_USER`; an account already on it is `AlreadyApplied`. |
| Change password | `CMD_API_USER_PASSWD` | |
| Single sign on | `CMD_API_LOGIN_KEYS`, type `one_time_url` | Created as `reseller\|user`, valid five minutes, usable once. The returned address is a secret and is never logged. |
| Usage | `CMD_API_SHOW_USER_CONFIG`, `CMD_API_SHOW_USER_USAGE` | Disk and traffic, used and limit, in bytes (DirectAdmin reports megabytes), and the mailboxes, databases and domains, used and limit, as counts. `unlimited` is no limit. DirectAdmin reports no inode figure, so the inode figures stay empty. |
| Login details | `CMD_API_SHOW_USER_CONFIG` | The user name, the domain, the address assigned to the account and the panel's sign in page. DirectAdmin never reveals a stored password, so the password is empty. Read only. |
| List packages | `CMD_API_PACKAGES_USER`, then `CMD_API_PACKAGES_USER` with `package` for each name | Every package with its disk and traffic limits in bytes and its mailbox, database and domain limits as counts. One request per package. A refusal of any request refuses the whole listing, so no package is hidden. |
| Test connection | `CMD_API_LOGIN_TEST`, `CMD_API_SHOW_USERS` | Never throws for a panel that cannot be reached. The version is not reported. |
| List accounts | `CMD_API_SHOW_USERS`, `CMD_API_SHOW_USER_CONFIG` | Pages of 50 in user name order; the cursor is the last user name of the page. A reseller level listing is refused as `Other` before any request. |

Every command is sent with `json=yes`. Reads are GET, changes are POST with a form body, so no password is ever in an address.
All calls go through the host's `IPanelTransport`; the plugin never creates its own `HttpClient`.

Whether an account exists is decided by `CMD_API_SHOW_USERS`, the accounts the signed in user owns, not by reading a sentence
of the panel: DirectAdmin gives the same generic error for a missing account and for one the user does not own, so reading one
account could not tell them apart. The panel's sentences are only used to pick a `PanelRefusalReason` (`DirectAdminRefusals`: the
short sentence first, the long one only if the short one matches nothing, with the values the caller sent removed), and are never
returned or logged.

## Credentials

The host server record supplies the DirectAdmin user in its user name and the secret in its **API token**. The secret is a
login key (recommended) or the password of that user, both go in the same basic authentication header. Use an administrator
or a reseller that owns the accounts. Leave the port empty for 2222. DirectAdmin is reached over HTTPS when the server's SSL
setting is on.

The login key must be allowed these commands: `CMD_API_LOGIN_TEST`, `CMD_API_SHOW_USERS`, `CMD_API_PACKAGES_USER`,
`CMD_API_SHOW_USER_CONFIG`, `CMD_API_SHOW_USER_USAGE`, `CMD_API_ACCOUNT_USER`, `CMD_API_SELECT_USERS`, `CMD_API_MODIFY_USER`,
`CMD_API_USER_PASSWD` and `CMD_API_LOGIN_KEYS`.

## Settings

None, so `plugin.json` has no `settings` and no `locales`: there is nothing to show an operator in three languages. Everything the
plugin needs arrives with the server (address, port, SSL switch, user and login key or password).

## Assumptions to verify against a real DirectAdmin

The tests run against a fake panel written from the DirectAdmin documentation, not against a real one. Check these on a test
server before the first release:

- Every command above answers JSON with `json=yes` in the query string, a list as `{"list": [...]}` or as a plain array, and
  an error as `{"error": "1", "text": "...", "details": "..."}`.
- `CMD_API_ACCOUNT_USER` accepts `ip=assign`.
- `CMD_API_SELECT_USERS` takes `suspend=Suspend` and `suspend=Unsuspend` with `location=CMD_SELECT_USERS`, and deletes with
  `confirmed=Confirm` and `delete=yes`.
- `CMD_API_LOGIN_KEYS` creates a `one_time_url` key for the acting user with `expiry=5m`, accepts our generated `key`, does not
  ask for the signed in user's password, and returns the sign in address as `url`. If it does need the password, the secret in
  the server record must be the password, not a login key.
- The English words `DirectAdminRefusals` looks for in a refusal sentence.
- `CMD_API_SHOW_USER_CONFIG` returns `suspended`, `domain`, `package`, `ip`, `quota` and `bandwidth` (megabytes) and `nemails`,
  `mysql` and `vdomains` (counts), and `CMD_API_SHOW_USER_USAGE` returns the same `quota`, `bandwidth`, `nemails`, `mysql` and
  `vdomains` as the amounts in use. These names are from the DirectAdmin documentation.
- `CMD_API_PACKAGES_USER` with `package` set to a name returns `quota`, `bandwidth`, `nemails`, `mysql` and `vdomains` for that
  package. This is from the DirectAdmin documentation.
- The `/api/` JSON endpoints of newer DirectAdmin releases are not used: the `CMD_API_*` commands cover every operation and
  exist on all supported versions.

## Gaps in the host

The plugin is built to the SDK contract. As of the Hostpanel checkout this was written against, the host cannot yet run it:

- `PluginActivator.CapabilityContracts` does not know `provisioningPanel`, so a plugin that lists it is left out as
  `CapabilityNotImplemented`.
- The host has no `IPanelTransport` implementation registered.
- `ProvisioningProviderFactory` and `ServerConnectionTester` do not look for plugin panels, and `ServerModule` is a fixed enum
  (`DirectAdmin = 2` exists) that is not mapped to the plugin's `serverModules` ids.
- The host does not call `IProvisioningPanelLoginPlugin` or `IProvisioningPanelPackagesPlugin` yet, so the login details and
  the package listing are tested through the SDK contract only.
- `PanelServerConnection` carries a password member since SDK 3.9.0, but a host fills it only from a release that reads it, so
  a user and password sign in still puts the password in the API token field, as every server saved so far has it there.

## Development

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

The marketplace pictures in `screenshots/` are rendered from the SVG sources in `design/`.

Read `rules/` before changing anything. Releases and the package folder are described in `rules/plugin.md`.

The layout differs from some sibling plugins on purpose: `plugin.json` and `assets/icon.svg` sit in the project folder
`src/Innovayse.Hostpanel.Plugins.DirectAdmin/`, next to the code that ships them, and `release.yml` stages the package from there.

## What the plugin does not do, and why

- **Server version.** No `CMD_API_*` command of the legacy API returns the DirectAdmin version, so the connection test reports the
  number of accounts only.
- **One call for every account's figures.** The legacy API has no command that returns the configuration or the usage of all
  users at once, so a page of the account listing costs one `CMD_API_SHOW_USER_CONFIG` request per account. The listing is paged
  by the cursor, 50 accounts a page, so the cost of one call is bounded.
- **Inode figures.** The DirectAdmin documentation lists no inode member for a configuration, a usage report or a package, so the
  inode figures of the usage and of a package are always empty.
- **Reseller accounts.** The plugin serves user accounts only. A create or a listing with the reseller level is refused as `Other`
  and never answered with users. The reseller commands exist, but an account created as a reseller is not in the user list, so
  every later operation on it would answer "not found" until the presence check also reads the resellers and knows whether the
  signed in user may list them. That needs a test on a real server first.
- **Single sign on to a given page.** The SDK names no pages a host may ask for and the plugin has no verified map from them to
  DirectAdmin pages, so every link opens the landing page.
- **Pending answers.** The legacy commands answer in the same request and have no job to follow, so no operation answers pending.
- **Refusal codes.** A refusal arrives as `error`, `text` and `details`, with no code, so `DirectAdminRefusals` reads the English
  sentences and the list under "Assumptions to verify" names that dependency.

## Brand assets

The DirectAdmin name and logo belong to their owner and are used here only to identify the integration. The logo comes from
the DirectAdmin website (https://www.directadmin.com/, the logo in the page header).

- `design/directadmin-logo.svg` is that header SVG complete, with its paths, shapes and colours unchanged. Only `role="img"`
  and a `<title>` were added.
- `assets/icon.svg` is the mark alone (the two arrow shapes of the logo). Compared with the header SVG, its `viewBox` is
  cropped to the mark, it has an `xmlns`, a `role` and a `<title>`, and the colours that the header SVG sets with the CSS
  classes `st2` and `st3` are written as `fill` attributes (`#0682B4` and `#31B7E9`, the same values), so a page that inlines the icon cannot clash
  with its own styles. The shapes and the transform are unchanged.
- The cover and the screenshots show the logo on the dark ground it is made for (its text is white), with clear space of at
  least half its height around it.
