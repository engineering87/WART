# Upgrading to 8.0

WART 8.0 focuses on security hardening and bug fixes. Most applications that already use an authenticated hub upgrade without code changes; review the breaking changes below.

## Breaking changes

### JWT keys shorter than 32 bytes are rejected

`AddWartMiddleware(HubType.JwtAuthentication, key)` and `AddJwtMiddleware(key)` throw `ArgumentException` at startup when the key is shorter than 32 bytes (UTF-8). HMAC-SHA256 requires at least 256 bits; in previous versions such keys made every token fail at runtime.

**Action:** use a random key of at least 32 characters.

### JWT tokens must have an expiration, and `nbf` is validated

The custom lifetime validator was replaced with the standard one. Tokens without `exp` are rejected and tokens used before their `nbf` time are rejected. No clock skew is tolerated, as before.

**Action:** make sure your tokens include `exp`, and that the clocks of the issuer and the server are synchronized.

### `access_token` in the query string only for hub requests

Previously the token was read from the query string for every request, including API calls. Now it is accepted only on hub endpoints.

**Action:** API clients must send `Authorization: Bearer <token>`.

### Undefined `HubType` values throw

`AddWartMiddleware` and `UseWartMiddleware` throw `ArgumentOutOfRangeException` for values that are not defined in `HubType`. Previously they silently fell back to the anonymous hub.

### Request payload changes

- Minimal API arguments are keyed by **parameter name** (`{ "order": { ... } }`) instead of `arg0`, `arg1`, ...
- `CancellationToken`, `HttpContext`, injected services, streams and uploaded files are no longer included. Previously, any of them caused the **whole** request payload to be empty.

**Action:** update clients that read `JsonRequestPayload` by position.

### Bounded event queue

The queue now holds at most 10,000 events and drops the oldest when full. Previously it was unbounded and could exhaust memory while no client was connected.

### Sensitive values are redacted

Values of properties whose names contain keywords such as `password`, `token`, `secret` or `iban` are replaced with `"***"` in events. Previously they were sent to every connected client.

**Action:** if clients need one of these values, remove the keyword or disable redaction ([Sensitive data](sensitive-data.md#configuring-the-keywords)).

### Logging

Successful sends are logged at `Debug` instead of `Information`, and payloads are never logged. Detailed SignalR errors are sent to clients only in the `Development` environment.

## Fixes and improvements

- Events include the response status code (`HttpStatusCode`).
- The queue capacity and the endpoint selection (opt-in mode) can be configured with `WartOptions` ([Configuration](configuration.md)).
- Applications that use only Minimal APIs no longer need `AddControllers()`; previously `UseWartMiddleware` failed at startup without it.
- `WartEvent` can be deserialized with `System.Text.Json` on the client; previously deserialization failed.
- The worker stops cleanly when the queue is completed, instead of spinning.
- The package no longer depends on `Duende.AspNetCore.Authentication.OAuth2Introspection`.
- The package ships XML documentation, Source Link and a symbol package.
