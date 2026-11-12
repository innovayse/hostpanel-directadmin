# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.1] - 2026-11-12

### Changed

- Built on `Hostpanel.Sdk` 3.7.0, pinned to `[3.7.0]`. The plugin needs a host of 3.7.0 or newer (`minHostVersion`).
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
