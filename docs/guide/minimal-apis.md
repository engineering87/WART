# Minimal APIs

Minimal APIs use the <xref:WART_Core.Filters.WartEndpointFilter> endpoint filter. No base class is needed: add it to an endpoint or to a route group with the extension methods in <xref:WART_Core.Middleware.WartEndpointExtensions>.

```csharp
using WART_Core.Enum;
using WART_Core.Middleware;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddWartMiddleware(HubType.JwtAuthentication, builder.Configuration["Wart:JwtKey"]!);

var app = builder.Build();
app.UseWartMiddleware(HubType.JwtAuthentication);

// A single endpoint
app.MapPost("/api/items", (Item item) => Results.Ok(item))
   .UseWart();

// Every endpoint of a route group
var orders = app.MapGroup("/api/orders").UseWart();
orders.MapGet("/", (IOrderService service) => service.All());
orders.MapPost("/", (Order order, IOrderService service) => service.Create(order));

app.Run();
```

Applications that use only Minimal APIs do not need `AddControllers()`: `UseWartMiddleware` maps the controllers only when they are registered.

## Extension methods

| Method | Applies to | Effect |
|---|---|---|
| `UseWart()` | `RouteHandlerBuilder`, `RouteGroupBuilder` | Broadcasts the calls to the endpoint, or to every endpoint of the group. |
| `ExcludeFromWart()` | `RouteHandlerBuilder` | Suppresses events for the endpoint, even if its group uses `UseWart()`. |
| `IncludeInWart()` | `RouteHandlerBuilder`, `RouteGroupBuilder` | Marks the endpoint, or the group, in [opt-in mode](excluding.md#opt-in-mode). |
| `WartGroup(params string[] groups)` | `RouteHandlerBuilder` | Sends the endpoint's events only to the given SignalR groups. |

```csharp
var api = app.MapGroup("/api").UseWart();

api.MapGet("/health", () => "ok").ExcludeFromWart();
api.MapPost("/admin/orders", (Order o) => Results.Ok(o)).WartGroup("admin", "managers");
```

`ExcludeFromWart()` and `WartGroup()` add <xref:WART_Core.Filters.ExcludeWartAttribute> and <xref:WART_Core.Filters.GroupWartAttribute> as endpoint metadata, so you can also apply the attributes directly to the handler method.

## What is captured

**Request** (`JsonRequestPayload`) is a JSON object with one property per handler parameter, keyed by **parameter name**:

```csharp
app.MapPut("/api/orders/{id}", (int id, Order order, IOrderService service, CancellationToken ct) => ...)
   .UseWart();
```

```json
{ "id": 42, "order": { "item": "book", "quantity": 2 } }
```

The following parameters are never included:

- services resolved from dependency injection (`[FromServices]` or types registered in the container);
- `HttpContext`, `HttpRequest`, `HttpResponse`, `ClaimsPrincipal`, `CancellationToken`;
- streams, `PipeReader`, `IFormFile` and `IFormFileCollection`.

**Response** (`JsonResponsePayload`) is the JSON serialization of the value returned by the handler. For `IResult` values such as `Results.Ok(order)`, it is the serialized result object, which contains the value and the status code.

The event's `HttpStatusCode` is the status code of the `IResult` (for example `201` for `Results.Created(...)`), or the response status code for handlers that return a plain value.

An event is generated after the handler completes; if the handler throws, no event is sent.

> [!TIP]
> Return typed results (`TypedResults.Ok(order)`) or plain values to get the cleanest response payloads.
