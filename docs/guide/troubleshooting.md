# Troubleshooting

## Clients connect but receive no events

- **Is the endpoint broadcast?** Controllers must inherit from a WART base controller; Minimal API endpoints need `.UseWart()`.
- **Does the action return a value?** Only results with a value (`ObjectResult`) generate events. `NoContent()`, `Ok()` without a value and exceptions do not. See [Controllers](controllers.md#what-generates-an-event).
- **Is the endpoint excluded?** Check for `[ExcludeWart]` on the action, the controller, or `ExcludeFromWart()`.
- **Is opt-in mode enabled?** With `WartOptions.EndpointSelection = OptIn`, only endpoints marked with `[IncludeWart]` / `IncludeInWart()` generate events ([Selecting endpoints](excluding.md#opt-in-mode)).
- **Is it group-restricted?** With `[GroupWart]`, only clients that connected with `?WartGroup=<name>` receive the event, and group names are case-sensitive.
- **Do the hub types match?** The base controller, `AddWartMiddleware` and `UseWartMiddleware` must use the same hub type (for example `WartControllerJwt` with `HubType.JwtAuthentication`).
- **Enable debug logging** for `WART_Core` to see each event being sent ([Delivery semantics](delivery.md#logging)).

## 401 Unauthorized when connecting (JWT)

- The token is signed with a different key, is expired, has no `exp` claim, or is used before its `nbf` time. Since 8.0 no clock skew is tolerated.
- Issuer or audience validation is enabled and the token does not match.
- The client sends the token in the query string to a URL that is not the hub. Only hub requests accept `access_token` in the query string.

## Startup fails with "The JWT token key must be at least 32 bytes"

Use a signing key of at least 32 bytes (256 bits). See [Upgrading to 8.0](upgrading.md#jwt-keys-shorter-than-32-bytes-are-rejected).

## Cookie hub: connection redirected to `/Account/Login`

The client is not signed in, so the cookie handler challenges the request with a redirect. Sign the user in with the `WartCookieAuth` scheme before connecting, and make sure the cookie is sent (same origin, or CORS with credentials). See [Authentication](authentication.md#cookie-authentication).

## Cookie hub: users are signed out after a restart

The Data Protection keys used to protect the cookie changed. Configure a persistent, shared key store.

## Browser client: CORS error during negotiation

Enable CORS with `AllowCredentials()` for the client origin and call `app.UseCors()` before `UseWartMiddleware`. See [Cross-origin browser clients](clients.md#cross-origin-browser-clients).

## `JsonRequestPayload` misses an argument

Arguments that are services, infrastructure types (`HttpContext`, `CancellationToken`, streams, files) or that cannot be serialized are skipped by design. See [Controllers](controllers.md#what-is-captured).

## Old events arrive when the first client connects

Events are queued while no client is connected and delivered when one connects (up to `WartOptions.QueueCapacity`, 10,000 by default, oldest dropped). See [Delivery semantics](delivery.md).
