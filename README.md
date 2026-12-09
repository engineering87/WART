<h1 align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/engineering87/WART/develop/assets/wart-logo-dark.svg">
    <source media="(prefers-color-scheme: light)" srcset="https://raw.githubusercontent.com/engineering87/WART/develop/assets/wart-logo.svg">
    <img src="https://raw.githubusercontent.com/engineering87/WART/develop/assets/wart-logo.png" alt="WART - WebAPI Real Time" width="300">
  </picture>
</h1>

<p align="center">
  <strong>Turn your ASP.NET Core Web API calls into real-time SignalR events.</strong>
</p>

<p align="center">
  <a href="https://www.nuget.org/packages/WART-Core"><img src="https://img.shields.io/nuget/v/WART-Core?logo=nuget&label=NuGet" alt="NuGet version"></a>
  <a href="https://www.nuget.org/packages/WART-Core"><img src="https://img.shields.io/nuget/dt/WART-Core?label=downloads" alt="NuGet downloads"></a>
  <a href="https://github.com/engineering87/WART/actions/workflows/ci.yml"><img src="https://github.com/engineering87/WART/actions/workflows/ci.yml/badge.svg?branch=develop" alt="CI"></a>
  <a href="https://codecov.io/gh/engineering87/WART"><img src="https://codecov.io/gh/engineering87/WART/branch/develop/graph/badge.svg" alt="Code coverage"></a>
  <img src="https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet" alt=".NET 10">
  <a href="https://github.com/engineering87/WART/actions/workflows/codeql.yml"><img src="https://github.com/engineering87/WART/actions/workflows/codeql.yml/badge.svg?branch=develop" alt="CodeQL"></a>
  <a href="https://scorecard.dev/viewer/?uri=github.com/engineering87/WART"><img src="https://api.scorecard.dev/projects/github.com/engineering87/WART/badge" alt="OpenSSF Scorecard"></a>
  <a href="https://github.com/engineering87/WART/blob/develop/LICENSE"><img src="https://img.shields.io/badge/license-MIT-yellow.svg" alt="License: MIT"></a>
  <a href="https://github.com/engineering87/WART/issues"><img src="https://img.shields.io/github/issues/engineering87/WART" alt="Open issues"></a>
  <a href="https://github.com/engineering87/WART"><img src="https://img.shields.io/github/stars/engineering87/WART?style=social" alt="GitHub stars"></a>
  <a href="https://github.com/sponsors/engineering87"><img src="https://img.shields.io/badge/Sponsor-%E2%9D%A4-pink" alt="Sponsor"></a>
</p>

<p align="center">
  <a href="https://engineering87.github.io/WART/"><strong>📚 Documentation</strong></a> ·
  <a href="https://engineering87.github.io/WART/guide/getting-started.html">Getting started</a> ·
  <a href="https://engineering87.github.io/WART/api/index.html">API reference</a>
</p>

WART is a lightweight .NET library that forwards your Web API calls to a SignalR hub.
It works with both **Controllers** and **Minimal APIs**: every call becomes a structured event with request and response details, delivered to connected clients in **real time**.
Hubs are protected with **JWT** or **Cookie** authentication.

> 📚 The complete documentation, with guides and the API reference, is available at **[engineering87.github.io/WART](https://engineering87.github.io/WART/)**.

## 📑 Table of Contents
- [Features](#-features)
- [Installation](#-installation)
- [How It Works](#-how-it-works)
- [Quick Start (JWT)](#-quick-start-jwt)
- [Cookie Authentication](#-cookie-authentication)
- [Minimal API Support](#-minimal-api-support)
- [Hub Names and Multiple Hubs](#-hub-names-and-multiple-hubs)
- [Client Example](#-client-example)
- [The WartEvent Payload](#-the-wartevent-payload)
- [Sensitive Data Redaction](#-sensitive-data-redaction)
- [Selecting Endpoints](#-selecting-endpoints)
- [Group-based Event Dispatching](#-group-based-event-dispatching)
- [Delivery Semantics](#-delivery-semantics)
- [Configuration](#-configuration)
- [Security Considerations](#-security-considerations)
- [Upgrading to 8.0](#-upgrading-to-80)
- [Building and Testing](#-building-and-testing)
- [Contributing](#-contributing)
- [License](#-license)
- [Contact](#-contact)

## ✨ Features
- Turns REST API calls into SignalR events for real-time clients.
- Works with **Controllers** (`WartControllerJwt`, `WartControllerCookie`) and **Minimal APIs** (`UseWart()` endpoint filter).
- JWT and Cookie authentication for SignalR hub connections.
- Sensitive values (passwords, tokens, secrets, card numbers, `[WartSensitive]` properties) redacted from events by default.
- Opt-out per endpoint with `[ExcludeWart]` / `.ExcludeFromWart()`, or opt-in mode where only marked endpoints generate events.
- Group-targeted dispatching with `[GroupWart("group")]` / `.WartGroup("group")`.
- Background, channel-based delivery with a configurable bounded queue and automatic retries.
- Events include method, path, HTTP status code, client address, request and response.

## 📦 Installation
WART 8.x targets **.NET 10** (ASP.NET Core 10). Install it from [NuGet](https://www.nuget.org/packages/WART-Core):

```bash
dotnet add package WART-Core
```

## 🔧 How It Works
**Controllers:** WART overrides `OnActionExecuting` and `OnActionExecuted` in a base controller.
**Minimal APIs:** WART uses an `IEndpointFilter` (`WartEndpointFilter`).

For every API request, WART:
1. Captures the request arguments and the response.
2. Wraps them in a `WartEvent`.
3. Enqueues the event; a background worker publishes it through the SignalR hub with the method name `Send`.

## 🚀 Quick Start (JWT)

Register WART in `Program.cs`:

```csharp
using WART_Core.Enum;
using WART_Core.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

// The signing key must be at least 32 bytes (256 bits). Keep it out of source control.
var jwtKey = builder.Configuration["Wart:JwtKey"]!;
builder.Services.AddWartMiddleware(HubType.JwtAuthentication, jwtKey);

var app = builder.Build();

// Maps your controllers and the hub at /warthub.
app.UseWartMiddleware(HubType.JwtAuthentication);

app.Run();
```

During development, store the key with [user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets):

```bash
dotnet user-secrets init
dotnet user-secrets set "Wart:JwtKey" "<a random string of at least 32 characters>"
```

Extend your API controllers from `WartControllerJwt`:

```csharp
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using WART_Core.Controllers;
using WART_Core.Hubs;

[ApiController]
[Route("api/[controller]")]
public class OrdersController : WartControllerJwt
{
    public OrdersController(IHubContext<WartHubJwt> hubContext, ILogger<WartControllerJwt> logger)
        : base(hubContext, logger) { }

    [HttpGet("{id}")]
    public ActionResult<Order> Get(int id) => new Order(id);
}
```

Only actions returning an `ObjectResult` (e.g. `Ok(value)`, `ActionResult<T>`) generate events.

### JWT validation rules
- The signing key (HMAC-SHA256) must be at least **32 bytes**; shorter keys fail at startup.
- Tokens must have an expiration (`exp`); `exp` and `nbf` are validated with no clock skew.
- To validate issuer and audience, register WART with `AddJwtMiddleware` instead of `AddWartMiddleware`:

  ```csharp
  using WART_Core.Authentication.JWT;

  builder.Services.AddJwtMiddleware(jwtKey, validIssuer: "https://issuer", validAudience: "wart-clients");
  ```
- Clients send the token in the `Authorization: Bearer <token>` header. For WebSockets and Server-Sent Events, where browsers cannot set headers, the token is also accepted from the `access_token` query string parameter, **only on hub endpoints**.

## 🍪 Cookie Authentication

```csharp
builder.Services.AddWartMiddleware(HubType.CookieAuthentication);
// ...
app.UseWartMiddleware(HubType.CookieAuthentication);
```

Controllers extend `WartControllerCookie` and use `IHubContext<WartHubCookie>`.
The authentication scheme is `WartCookieAuth` and the cookie is named `WART.AuthCookie` (1 hour, sliding expiration).
Your application signs users in with that scheme; to customize the login and access-denied paths, call `AddCookieMiddleware(loginPath, accessDeniedPath)` from `WART_Core.Authentication.Cookie`.

> ⚠️ Data Protection keys are persisted to a `keys` folder next to the application binaries. In production (containers, multiple instances) configure a shared, protected key store.

## 🔌 Minimal API Support
Add `UseWart()` to an endpoint or a route group. No base controller is needed, and applications that use only Minimal APIs do not need `AddControllers()`.

```csharp
using WART_Core.Enum;
using WART_Core.Middleware;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddWartMiddleware(HubType.JwtAuthentication, jwtKey);

var app = builder.Build();
app.UseWartMiddleware(HubType.JwtAuthentication);

app.MapGet("/api/items", () => new[] { "item1", "item2" })
   .UseWart();

app.MapPost("/api/items", (Item item) => item)
   .UseWart();

// All endpoints of a group
var orders = app.MapGroup("/api/v2/orders").UseWart();
orders.MapGet("/", () => GetOrders());
orders.MapPost("/", (Order o) => CreateOrder(o));

// Exclusion and group-based dispatching
app.MapGet("/api/health", () => "ok").UseWart().ExcludeFromWart();
app.MapPost("/api/admin/orders", (Order o) => CreateOrder(o)).UseWart().WartGroup("admin", "managers");

app.Run();
```

Request arguments are recorded by **parameter name** (e.g. `{ "item": { ... } }`).
Injected services, `HttpContext`, `CancellationToken`, streams and uploaded files are never included.

## 🧭 Hub Names and Multiple Hubs
By default the hub is mapped at `/warthub`. You can choose the path, or map the same hub on several paths:

```csharp
app.UseWartMiddleware("orders-hub", HubType.JwtAuthentication);

app.UseWartMiddleware(new[] { "orders", "products", "notifications" }, HubType.JwtAuthentication);
```

All paths share the same event stream: every connected client receives every event (subject to groups).

## 💻 Client Example

```csharp
using Microsoft.AspNetCore.SignalR.Client;

var hubConnection = new HubConnectionBuilder()
    .WithUrl("https://localhost:5001/warthub", options =>
    {
        options.AccessTokenProvider = () => Task.FromResult(GetJwtToken());
    })
    .WithAutomaticReconnect()
    .Build();

hubConnection.On<string>("Send", json =>
{
    var wartEvent = JsonSerializer.Deserialize<WartEvent>(json);
    Console.WriteLine($"{wartEvent.HttpMethod} {wartEvent.HttpPath}");
});

await hubConnection.StartAsync();
```

A complete console client (JWT, Cookie and anonymous) is available in [`src/WART-Client`](https://github.com/engineering87/WART/tree/develop/src/WART-Client).

## 🧾 The WartEvent Payload
Each event is sent as a JSON string:

```json
{
  "EventId": "3f9b6f0e-2c1e-4d3c-9a57-0c2a6a3f6b21",
  "TimeStamp": "2026-12-09T10:15:30.123+01:00",
  "UtcTimeStamp": "2026-12-09T09:15:30.123Z",
  "HttpMethod": "POST",
  "HttpPath": "/api/orders",
  "HttpStatusCode": 201,
  "RemoteAddress": "203.0.113.10",
  "JsonRequestPayload": { "order": { "id": 42, "item": "book" } },
  "JsonResponsePayload": { "id": 42, "item": "book", "status": "created" },
  "ExtraInfo": ""
}
```

On .NET clients, deserialize it into `WART_Core.Entity.WartEvent` and use `GetRequestObject<T>()` / `GetResponseObject<T>()` to read the payloads as typed objects.

## 🙈 Sensitive Data Redaction
Values of properties whose names contain keywords such as `password`, `token`, `secret`, `apikey` or `iban` are replaced with `"***"` in events, at any depth. The API request and response are not changed. Mark properties with other names with `[WartSensitive]`, and adjust the keywords with `WartOptions`:

```csharp
public record Customer(string Name, [property: WartSensitive] string TaxCode);

builder.Services.Configure<WartOptions>(options =>
{
    options.SensitiveKeywords.Add("birthdate");
    options.SensitiveKeywords.Remove("token");
});
```

See [Sensitive data](https://engineering87.github.io/WART/guide/sensitive-data.html) for the full rules.

## 🚦 Selecting Endpoints
By default every WART endpoint generates events. Decorate an action (or a whole controller) with `[ExcludeWart]` to prevent it from generating events, for example for endpoints that return sensitive data:

```csharp
[HttpGet("{id}")]
[ExcludeWart]
public ActionResult<TestEntity> Get(int id)
{
    var item = Items.FirstOrDefault(x => x.Id == id);
    return item is null ? NotFound() : item;
}
```

For Minimal APIs use `.ExcludeFromWart()`.

In large APIs it can be simpler to list the endpoints that **should** generate events. Enable the opt-in mode and mark them with `[IncludeWart]` (Minimal APIs: `.IncludeInWart()`); `[ExcludeWart]` still wins:

```csharp
builder.Services.Configure<WartOptions>(o => o.EndpointSelection = WartEndpointSelection.OptIn);

[HttpPost]
[IncludeWart]
public ActionResult<Order> Create(Order order) => _orders.Create(order);

app.MapPost("/api/payments", (Payment p) => Results.Created($"/api/payments/{p.Id}", p)).UseWart().IncludeInWart();
```

## 👥 Group-based Event Dispatching
Events can be restricted to one or more SignalR groups.

**Server side:** decorate the action with `[GroupWart]` (Minimal APIs: `.WartGroup(...)`). Pass all groups in a single attribute:

```csharp
[HttpPost]
[GroupWart("SampleGroupName")]
public ActionResult<TestEntity> Post([FromBody] TestEntity entity)
{
    Items.Add(entity);
    return entity;
}
```

**Client side:** join a group by adding `WartGroup` to the hub URL:

```csharp
.WithUrl("https://localhost:5001/warthub?WartGroup=SampleGroupName", options => { ... })
```

Only clients connected to that group receive the event; actions without `[GroupWart]` are broadcast to all clients.
Group subscription requires an **authenticated** connection (JWT or Cookie hub). Any authenticated client can join any group, so do not use groups as an authorization boundary.

## 🚚 Delivery Semantics
- Events are queued in memory and sent by a background worker, so API responses are never delayed by SignalR.
- While no client is connected, events are kept in the queue and delivered when the first client connects.
- The queue holds at most **10,000** events by default (`WartOptions.QueueCapacity`); when it is full the **oldest** events are dropped.
- A failed send is retried up to **5** times with exponential backoff (200 ms, doubling at each attempt), then dropped.
- The queue is per process: in a scaled-out deployment, each instance broadcasts its own events (use a SignalR backplane such as Azure SignalR or Redis to reach clients connected to other instances).

## 🧩 Configuration
WART works without configuration. To change its behaviour, configure `WartOptions` after `AddWartMiddleware`, in code or from `appsettings.json`:

```csharp
builder.Services.Configure<WartOptions>(options =>
{
    options.QueueCapacity = 50_000;                              // default 10,000
    options.EndpointSelection = WartEndpointSelection.OptIn;     // default All
    options.SensitiveKeywords.Add("taxcode");                    // added to the defaults
});

// or: builder.Services.Configure<WartOptions>(builder.Configuration.GetSection("Wart"));
```

| Option | Default | Description |
|---|---|---|
| `QueueCapacity` | `10000` | Maximum number of events waiting to be sent; the oldest are dropped when full. |
| `EndpointSelection` | `All` | `All` or `OptIn` (only `[IncludeWart]` / `.IncludeInWart()` endpoints). |
| `RedactSensitiveData` | `true` | Replaces sensitive values with `"***"` in events. |
| `SensitiveKeywords` | passwords, tokens, secrets, ... | Keywords that identify sensitive property names. |

Invalid values stop the application at startup. See [Configuration](https://engineering87.github.io/WART/guide/configuration.html).

## 🔐 Security Considerations
WART broadcasts request arguments, response bodies, paths and client IP addresses. Treat the hub as a sensitive data feed:

- **Always use an authenticated hub** (`HubType.JwtAuthentication` or `HubType.CookieAuthentication`). The unauthenticated mode (`HubType.NoAuthentication`, `AddWartMiddleware()`, `UseWartMiddleware()` without a hub type) is **obsolete** and lets any anonymous client receive all events.
- Every authenticated client receives every event that is not group-restricted. Sensitive values are redacted by default; exclude endpoints that handle highly sensitive data with `[ExcludeWart]`.
- Event payloads are never written to logs; the worker logs only event id, method and path at `Debug` level.
- Detailed SignalR errors are sent to clients only in the `Development` environment.
- An undefined `HubType` value throws at startup instead of falling back to the unauthenticated hub.

| Mode | Hub class | Controller base class | Status |
|---|---|---|---|
| JWT (Bearer token) | `WartHubJwt` | `WartControllerJwt` | ✅ Recommended |
| Cookie | `WartHubCookie` | `WartControllerCookie` | ✅ Recommended |
| No authentication | `WartHub` | `WartController` | ⚠️ Obsolete, local development only |

## 🔄 Upgrading to 8.0
Version 8.0 contains security hardening and bug fixes with these breaking changes:

- JWT signing keys shorter than 32 bytes are rejected at startup.
- JWT tokens without `exp` are rejected; `nbf` is now validated.
- The `access_token` query string parameter is accepted only on hub endpoints, not on regular API calls.
- An undefined `HubType` value throws `ArgumentOutOfRangeException`.
- Minimal API request payload keys are parameter names instead of `arg0`, `arg1`, ...
- `CancellationToken`, `HttpContext`, injected services, streams and files are no longer part of the request payload (previously they caused the whole payload to be empty).
- The event queue is bounded (10,000 events, oldest dropped).
- Event payloads are no longer logged, and successful sends are logged at `Debug` instead of `Information`.
- Sensitive values (properties named like passwords, tokens, secrets and card numbers) are replaced with `"***"` in events.

`WartEvent` can now also be deserialized with `System.Text.Json` on the client (it previously failed). See [Upgrading to 8.0](https://engineering87.github.io/WART/guide/upgrading.html) for the details and the actions to take.

## 🧪 Building and Testing

```bash
dotnet build src/WART-WebApiRealTime.sln
dotnet test --solution src/WART-WebApiRealTime.sln
```

The repository includes sample apps for controllers ([`src/WART-WebApiRealTime`](https://github.com/engineering87/WART/tree/develop/src/WART-WebApiRealTime)) and Minimal APIs ([`src/WART-MinimalApi`](https://github.com/engineering87/WART/tree/develop/src/WART-MinimalApi)).
The logo assets in [`assets`](https://github.com/engineering87/WART/tree/develop/assets) are generated by `dotnet run assets/generate-logo.cs`.

The documentation site is built with [DocFX](https://dotnet.github.io/docfx/) from the [`docs`](https://github.com/engineering87/WART/tree/develop/docs) folder and published to GitHub Pages on every push to `develop`. To preview it locally:

```bash
dotnet tool restore
dotnet docfx docs/docfx.json --serve
```

## 🤝 Contributing
Contributions are welcome! Please read the [contributing guide](https://github.com/engineering87/WART/blob/develop/CONTRIBUTING.md) for the development setup, the pull request checklist and the commit message conventions.

 * [Open an issue](https://github.com/engineering87/WART/issues/new/choose) if you find a bug or have a suggestion
 * Report security vulnerabilities privately, as described in the [security policy](https://github.com/engineering87/WART/blob/develop/SECURITY.md)
 * Submit a pull request against the `develop` branch

See the [changelog](https://github.com/engineering87/WART/blob/develop/CHANGELOG.md) for the changes in each version. Everyone participating in the project is expected to follow the [code of conduct](https://github.com/engineering87/WART/blob/develop/CODE_OF_CONDUCT.md).

## 📄 License
WART is available under the [MIT License](https://github.com/engineering87/WART/blob/develop/LICENSE).

## 📬 Contact
Please contact francesco.delre[at]protonmail.com for any details.
