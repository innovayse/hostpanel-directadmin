# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.4.0] - 2026-12-03

### Added

- Reseller accounts: the plugin implements `IProvisioningPanelResellerPlugin` (capability `provisioningPanelReseller`). A create at the
  reseller level or through `CreateResellerAsync` uses `CMD_API_ACCOUNT_RESELLER`, idempotent on the user name; a name held by the
  other kind of account is refused as `Other` and left alone. Listing resellers reads `CMD_API_SHOW_RESELLERS`, in pages of 50.
- Account name rules: the plugin implements `IProvisioningPanelAccountRulesPlugin` (capability `provisioningPanelAccountRules`), so
  the host refuses a user name or a domain the panel would refuse when an operator saves it, with no request to the panel.
- The product option `ip` chooses the address of a new user account (`assign`, the default, or an IPv4 or IPv6 address); anything
  else is refused as `Other` before any request.
- Single sign on honours `PanelSsoContext.TargetPath` as the key's `redirect-url` when it is a plain path of the panel; any other
  target opens the landing page.
- The connection test answers `CredentialsMissing` for a server without a user or a secret.
- A server whose secret is in the password member of the connection (and not in the API token) is served; the token wins when both are saved.

### Changed

- The plugin is built on Hostpanel.Sdk 3.19.0 and `minHostVersion` is 0.12.0, the first host release that ships it. `plugin.json`
  names `sdkPackageVersion` 3.19.0.
- An operation on an account reads that account by name instead of listing every user of the reseller first. The list is read only
  when that read is refused, to tell a missing account from one that cannot be read, and the configuration read that finds the
  account is the one the operation uses, so a suspend or a usage read costs one read less.

### Notes

- The panel version stays unreported: the DirectAdmin documentation lists no command that returns it.
- The licence stays proprietary: `LICENSE`, `plugin.json` and the README agree.

## [1.3.1] - 2026-11-25

### Fixed

- A one time sign in key whose answer holds no usable address no longer ends in an exception that the host answers with a
  gateway error. It is a refusal with the reason `Other`, and the plugin logs that the answer held no address, without the answer.
- The tests now cover a key refused for lack of permission (`AccessDenied`), a key the panel rejects with HTTP 403
  (`AccessDenied`), a refusal in words the plugin does not know (`Other`) and an answer with no address, an unparseable
  address or an address that is not http or https.
- `minHostVersion` is now 0.9.0. The 1.3.0 entry named 0.8.0, but that host ships Hostpanel.Sdk 3.10.0, and a host refuses a
  plugin built on a newer SDK than its own, so 0.9.0 is the first host release that can load this plugin.

### Notes

- The plugin checks only that the address is an absolute http or https address. That the address is https and on the
  server's own host is enforced once by the host for every panel plugin, so the plugin does not repeat it.

## [1.3.0] - 2026-11-21

### Added

- Login details: the host can read the user name, the domain, the address assigned to the account and the panel's sign in
  page of an account. The password is always empty, because DirectAdmin never reveals a stored password. The plugin declares
  the capability `provisioningPanelLogin`.
- Package listing: the host can list the packages of a server with their disk and traffic limits in bytes and their mailbox,
  database and domain limits. A refusal of any request refuses the whole listing. The plugin declares the capability
  `provisioningPanelPackages`.
- Usage now also reports the mailboxes, databases and domains, used and limit. DirectAdmin documents no inode figure, so the
  inode figures stay empty.

### Changed

- A create or a listing with the reseller level is refused as `Other` before any request. Until now the level was ignored and
  a reseller create made an ordinary user.
- The account figures are one record shared by the configuration, the usage report and the package listing, read by one
  function, instead of two records read in two places.

## [1.2.0] - 2026-11-21

### Changed

- The plugin is built on Hostpanel.Sdk 3.11.0.
- The address of a server (the scheme from the saved HTTPS setting, the host, the port, and the brackets around an IPv6
  literal) is built by the SDK's `PanelServerAddress` and no longer by a copy in the endpoint, so the plugin and the host
  spell it the same way. The default port stays 2222. A host name that carries a path, a query, credentials, a percent sign
  or white space is refused before any request, as before for the first three and now for the rest. The unused port range
  constants are removed, and a test pins the brackets of an IPv6 literal.
- `minHostVersion` is now 0.8.0, the first host release that ships Hostpanel.Sdk 3.11.0. The plugin calls `PanelServerAddress`, which is new in 3.11.0, and an older host does not have it, so the call would fail there with a missing type error.

## [1.1.0] - 2026-11-20

### Changed

- A create for a client without an e-mail address is refused with the reason `Other` before any request. The plugin no longer sends the invented address `user@domain`.
- The README and `rules/plugin.md` describe the real package layout, where `plugin.json` and `assets/icon.svg` live in the project folder, and say why the plugin declares no settings. The note about the missing password member now says it holds for SDK 3.7.0, the version the plugin pins.
- The README lists what the legacy API cannot give: the server version, the figures of all accounts in one call, and refusal codes.

## [1.0.1] - 2026-11-12

### Changed

- Built on `Hostpanel.Sdk` 3.7.0, pinned to `[3.7.0]`.
- Panel answers are read through `PluginHttp`: the request has a 30 second deadline, the body is limited to 8 MiB, the
  final host is checked, and a refused or dropped connection, a timeout, an oversized answer or an answer from another
  host reaches the host as one `DirectAdminApiException` that holds no address.
- The client is created with `IPanelTransport.CreateClient(server)`, so the operator's "accept a self signed
  certificate" setting works for DirectAdmin servers.
- The masked password of a new user prints with `SecretMask.Text` instead of a private copy of the mask.

### Added

- Tests with the SDK contract checks `PluginHttpContract.AssertRedirectIsNotFollowedAsync` and
  `PanelTransportContract.AssertSelfSignedIsRefusedByDefaultAsync` and
  `AssertSelfSignedIsAcceptedForTheServerOnlyAsync`.

## [1.0.0] - 2026-11-11

### Added

- The icon, cover and screenshots use the official DirectAdmin logo, unchanged.
- First release: the DirectAdmin panel plugin for Hostpanel, built on `Hostpanel.Sdk` 3.5.0. It creates, suspends, unsuspends and terminates accounts, changes the package and the password, issues a one time sign in link, reads usage, tests the connection and lists accounts for reconciliation.
