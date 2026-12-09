# Security

WART turns your API traffic into a data feed: request arguments, response bodies, paths and client IP addresses are sent to the hub's clients. Treat the hub with the same care as the data your API handles.

## Checklist for production

- [ ] Use `HubType.JwtAuthentication` or `HubType.CookieAuthentication`. Never use the anonymous hub outside local experiments.
- [ ] Use a random JWT signing key of at least 32 bytes, stored in a secret store, not in source code or `appsettings.json`.
- [ ] Issue short-lived tokens, and configure issuer and audience validation ([Authentication](authentication.md#issuer-and-audience)).
- [ ] Review the [sensitive data](sensitive-data.md) keywords for your domain, and mark sensitive properties with unrevealing names with `[WartSensitive]`.
- [ ] Exclude endpoints that handle highly sensitive data with `[ExcludeWart]` / `ExcludeFromWart()`, or use [opt-in mode](excluding.md#opt-in-mode) so that new endpoints are not broadcast until you include them ([Selecting endpoints](excluding.md)).
- [ ] Do not rely on groups to hide data from authenticated clients ([Groups](groups.md#rules)).
- [ ] Serve the hub over HTTPS only.
- [ ] For Cookie authentication, configure a protected, shared Data Protection key store.
- [ ] Behind a proxy, configure the known proxies so that `RemoteAddress` cannot be spoofed ([Forwarded headers](hubs.md#forwarded-headers)).

## Who receives what

| Endpoint configuration | Recipients |
|---|---|
| `[ExcludeWart]` / `ExcludeFromWart()` | Nobody. |
| `[GroupWart("g")]` / `WartGroup("g")` | Authenticated clients that joined group `g`. |
| No attribute | **Every** authenticated client connected to the hub. |

Any authenticated client can join any group. If different users must see different data, exclude the endpoint from WART and publish tailored notifications yourself.

## Built-in protections

| Protection | Details |
|---|---|
| Authenticated hubs | `WartHubJwt` and `WartHubCookie` require an authenticated user (`[Authorize]`). |
| Group subscriptions | Allowed only for authenticated connections. |
| Strict JWT validation | Signature, expiration (required, no clock skew), not-before; key of at least 256 bits enforced at startup. |
| Tokens in URLs | `access_token` is read from the query string only for hub requests, never for API calls. |
| No error disclosure | JWT validation errors are not described to clients; detailed SignalR errors are enabled only in `Development`. |
| Sensitive data redaction | Values of properties named like passwords, tokens, secrets and card numbers, and of `[WartSensitive]` properties, are replaced with `***` before events are queued ([Sensitive data](sensitive-data.md)). |
| No payloads in logs | The worker logs only event id, method and path; payloads are never logged. User-provided values are sanitized before logging. |
| Fail-safe configuration | An undefined `HubType` throws at startup instead of falling back to the anonymous hub. |
| Bounded memory | The event queue is limited to 10,000 events. |

## Verifying the package

Starting with 8.0.0, every package released by the [release workflow](https://github.com/engineering87/WART/blob/develop/.github/workflows/release.yml) has a signed build provenance attestation. It proves that the package was built by GitHub Actions from this repository, and that it was not modified afterwards. To verify a downloaded package with the [GitHub CLI](https://cli.github.com/):

```bash
gh attestation verify WART-Core.8.0.0.nupkg --repo engineering87/WART
```

The attestation is also attached to each [GitHub release](https://github.com/engineering87/WART/releases) as `WART-Core.<version>.intoto.jsonl`.

## Reporting a vulnerability

Please report security issues privately through [GitHub security advisories](https://github.com/engineering87/WART/security/advisories/new) rather than public issues.
