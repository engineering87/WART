# Changelog

All notable changes to WART are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [8.0.0] - 2026-12-09

Security hardening, new configuration options and bug fixes. **Contains breaking changes**: see [Upgrading to 8.0](https://engineering87.github.io/WART/guide/upgrading.html).

### Security

- Sensitive values in event payloads are redacted by default: properties whose names contain keywords such as `password`, `token`, `secret` or `iban`, and properties marked with the new `[WartSensitive]` attribute. Configurable with `WartOptions`.
- JWT keys shorter than 32 bytes are rejected at startup.
- JWT tokens must have an expiration; `nbf` is validated and no clock skew is tolerated.
- `access_token` is read from the query string only for hub requests; API calls must use the `Authorization` header.
- Token validation error details are no longer sent to clients.
- Request and response payloads are never logged; successful sends are logged at `Debug`.
- Detailed SignalR errors are sent to clients only in the `Development` environment.
- Undefined `HubType` values throw instead of falling back to the anonymous hub.

### Changed

- Minimal API request arguments are keyed by parameter name instead of `arg0`, `arg1`, ...
- The event queue is bounded (10,000 events by default, configurable) and drops the oldest when full.
- The package no longer depends on `Duende.AspNetCore.Authentication.OAuth2Introspection`.

### Fixed

- Applications that use only Minimal APIs no longer fail at startup: `UseWartMiddleware` maps the controllers only when `AddControllers()` was called.
- The Minimal API sample starts again, uses a JWT-authenticated hub and registers the endpoints API explorer required by Swagger.
- `CancellationToken`, `HttpContext`, injected services, streams and uploaded files no longer cause the whole request payload to be empty: they are skipped.
- `WartEvent` can be deserialized with `System.Text.Json`.
- The event worker stops cleanly when the queue is completed instead of spinning.

### Added

- `WartEvent.HttpStatusCode`: the response status code of the call.
- `WartOptions`, configurable in code or from configuration and validated at startup: queue capacity (`QueueCapacity`), endpoint selection (`EndpointSelection`) and sensitive data redaction.
- Opt-in mode: with `EndpointSelection = OptIn`, only endpoints marked with `[IncludeWart]` / `IncludeInWart()` generate events.
- XML documentation, Source Link and symbol package.
- Documentation site: <https://engineering87.github.io/WART/>.
- Signed build provenance attestation for the released package.

## Earlier versions

For versions up to 7.1.0, see the [release history on NuGet](https://www.nuget.org/packages/WART-Core#versions-body-tab) and the [repository tags](https://github.com/engineering87/WART/tags).

[8.0.0]: https://github.com/engineering87/WART/compare/7.1.0...HEAD
