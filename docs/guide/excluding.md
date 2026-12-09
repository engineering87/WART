# Excluding endpoints

Some endpoints should never be broadcast: login, password or token endpoints, endpoints that return personal data, health checks, or endpoints with large responses.

## Controllers

Apply <xref:WART_Core.Filters.ExcludeWartAttribute> to an action:

```csharp
[HttpPost("login")]
[ExcludeWart]
public ActionResult<TokenResponse> Login(LoginRequest request) => _auth.Login(request);
```

or to the whole controller:

```csharp
[ExcludeWart]
public class AccountController : WartControllerJwt
{
    // No action of this controller generates events.
}
```

## Minimal APIs

Use `ExcludeFromWart()`:

```csharp
var api = app.MapGroup("/api").UseWart();

api.MapGet("/health", () => "ok").ExcludeFromWart();
```

or apply the attribute to the handler:

```csharp
api.MapPost("/login", [ExcludeWart] (LoginRequest request, IAuthService auth) => auth.Login(request));
```

Alternatively, simply do not call `UseWart()` on endpoints that must not be broadcast.

## How it works

The exclusion is checked twice: when the request completes (no event is created) and again by the background worker before sending. An excluded endpoint therefore never produces an event, even if it is also decorated with `[GroupWart]`.
