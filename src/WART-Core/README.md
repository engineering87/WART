# WART - WebAPI Real Time

Turn your ASP.NET Core Web API calls into real-time SignalR events.

Every call to a **Controller** or **Minimal API** endpoint becomes a structured event, pushed through an authenticated **SignalR** hub to dashboards, services and any other connected client, without slowing down your API.

📚 **[Documentation](https://engineering87.github.io/WART/)** · [Getting started](https://engineering87.github.io/WART/guide/getting-started.html) · [API reference](https://engineering87.github.io/WART/api/index.html) · [Changelog](https://github.com/engineering87/WART/blob/develop/CHANGELOG.md) · [GitHub](https://github.com/engineering87/WART)

## How it works

1. **Capture**: a filter records the request arguments and the response of each call.
2. **Queue**: the event is written to a bounded in-memory queue, and the API responds immediately.
3. **Deliver**: a background worker sends the event through the SignalR hub to all clients, or only to selected groups, with automatic retries.

## Features

- **Controllers and Minimal APIs**: a base controller or a single `UseWart()` call.
- **Secure by default**: JWT or Cookie authentication on the hub; passwords, tokens and other sensitive values are redacted from events.
- **You choose what is sent**: exclude endpoints, or broadcast only the ones you opt in; target SignalR groups.
- **Rich events**: method, path, status code, client address, timestamps, request and response.
- **Non-blocking delivery**: a configurable bounded queue and retries keep your API fast.

## Getting started

Register WART in `Program.cs`:

```csharp
using WART_Core.Enum;
using WART_Core.Middleware;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();

// HMAC key of at least 32 bytes: keep it in user secrets or a key vault.
builder.Services.AddWartMiddleware(HubType.JwtAuthentication, builder.Configuration["Wart:JwtKey"]!);

var app = builder.Build();
app.UseWartMiddleware(HubType.JwtAuthentication);   // maps the controllers and the hub at /warthub
app.Run();
```

Choose the endpoints to broadcast. For a Controller, inherit from `WartControllerJwt`. For Minimal APIs, call `UseWart()`:

```csharp
public class OrdersController(IHubContext<WartHubJwt> hub, ILogger<WartControllerJwt> logger)
    : WartControllerJwt(hub, logger)
{
    [HttpPost]
    public ActionResult<Order> Create(Order order) => Created($"/orders/{order.Id}", order);
}

app.MapGroup("/api/products").UseWart();
```

Clients connect to `/warthub` with a JWT and receive each event as JSON on the `Send` method:

```json
{
  "EventId": "3f9b6f0e-2c1e-4d3c-9a57-0c2a6a3f6b21",
  "UtcTimeStamp": "2026-12-09T09:15:30.123Z",
  "HttpMethod": "POST",
  "HttpPath": "/orders",
  "HttpStatusCode": 201,
  "RemoteAddress": "203.0.113.10",
  "JsonRequestPayload": { "order": { "id": 42, "item": "book", "paymentToken": "***" } },
  "JsonResponsePayload": { "id": 42, "item": "book" }
}
```

## Controlling what is sent

| To | Controllers | Minimal APIs |
|---|---|---|
| Exclude an endpoint | `[ExcludeWart]` | `.ExcludeFromWart()` |
| Broadcast only selected endpoints (opt-in mode) | `[IncludeWart]` | `.IncludeInWart()` |
| Send only to SignalR groups | `[GroupWart("admin")]` | `.WartGroup("admin")` |
| Redact a property | `[WartSensitive]` | `[WartSensitive]` |

Global behaviour, such as the queue capacity and the opt-in mode, is configured with `WartOptions`. See [Configuration](https://engineering87.github.io/WART/guide/configuration.html).

## Security

WART broadcasts request arguments, responses, paths and client IP addresses: use an authenticated hub (JWT or Cookie) and exclude the endpoints that handle highly sensitive data. Read the [security checklist](https://engineering87.github.io/WART/guide/security.html) before going to production.

## Upgrading from 7.x

Version 8.0 contains breaking changes, mainly stricter JWT validation and a different request payload format for Minimal APIs. See [Upgrading](https://engineering87.github.io/WART/guide/upgrading.html).

## License

[MIT](https://github.com/engineering87/WART/blob/develop/LICENSE)
