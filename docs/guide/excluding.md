# Selecting endpoints

By default every WART endpoint generates events. You can **exclude** the endpoints that must not be broadcast, or switch to **opt-in** mode, where only the endpoints you mark generate events.

## Excluding endpoints

Some endpoints should never be broadcast: login, password or token endpoints, endpoints that return personal data, health checks, or endpoints with large responses.

### Controllers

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

### Minimal APIs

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

## Opt-in mode

In large APIs it is often simpler to list the endpoints that **should** generate events. Set <xref:WART_Core.Configuration.WartOptions.EndpointSelection> to `OptIn`:

```csharp
builder.Services.Configure<WartOptions>(options =>
    options.EndpointSelection = WartEndpointSelection.OptIn);
```

Then mark the endpoints with <xref:WART_Core.Filters.IncludeWartAttribute> (Controllers) or `IncludeInWart()` (Minimal APIs):

```csharp
// Controllers: an action, or the whole controller
[HttpPost]
[IncludeWart]
public ActionResult<Order> Create(Order order) => _orders.Create(order);

// Minimal APIs: an endpoint, or a whole route group
var api = app.MapGroup("/api").UseWart();
api.MapPost("/orders", (Order o) => Results.Created($"/api/orders/{o.Id}", o)).IncludeInWart();
api.MapGroup("/payments").IncludeInWart();
```

The rules:

| Endpoint | `All` (default) | `OptIn` |
|---|---|---|
| No attribute | ✅ events | ❌ no events |
| `[IncludeWart]` / `IncludeInWart()` | ✅ events | ✅ events |
| `[ExcludeWart]` / `ExcludeFromWart()` | ❌ no events | ❌ no events |
| Both include and exclude | ❌ no events | ❌ no events |

Minimal API endpoints still need `UseWart()`: `IncludeInWart()` only marks them.

## How it works

The selection is checked when the request starts, so skipped endpoints do not even capture their arguments, and again when the request completes. Excluded endpoints are also skipped by the background worker before sending. An excluded endpoint therefore never produces an event, even if it is also decorated with `[GroupWart]` or `[IncludeWart]`.
