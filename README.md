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
  <a href="https://engineering87.github.io/WART/api/index.html">API reference</a> ·
  <a href="https://github.com/engineering87/WART/blob/develop/CHANGELOG.md">Changelog</a>
</p>

WART is a lightweight .NET library that turns your Web API calls into real-time events.
Every call to a **Controller** or **Minimal API** endpoint becomes a structured event, pushed through an authenticated **SignalR** hub to dashboards, services and any other connected client, without slowing down your API.

## 🔧 How it works

```mermaid
flowchart LR
    client(["HTTP client"])
    subgraph app ["Your ASP.NET Core API"]
        endpoint["Endpoint<br/>+ WART filter"]
        queue[("Event<br/>queue")]
        hub{{"SignalR hub<br/>/warthub"}}
    end
    subscribers(["Connected<br/>clients"])

    client -->|"request"| endpoint
    endpoint -.->|"response"| client
    endpoint -->|"WartEvent"| queue
    queue -->|"background<br/>worker"| hub
    hub -->|"Send(json)"| subscribers
```

1. **Capture**: a filter records the request arguments and the response of each call.
2. **Queue**: the event is written to a bounded in-memory queue, and the API responds immediately.
3. **Deliver**: a background worker sends the event to all clients, or only to selected groups, with automatic retries.

## ✨ Features

- **Controllers and Minimal APIs**: a base controller or a single `UseWart()` call.
- **Secure by default**: JWT or Cookie authentication on the hub; passwords, tokens and other sensitive values are redacted from events.
- **You choose what is sent**: exclude endpoints, or broadcast only the ones you opt in; target SignalR groups.
- **Rich events**: method, path, status code, client address, timestamps, request and response.
- **Non-blocking delivery**: a configurable bounded queue and retries keep your API fast.

## 🚀 Getting started

Install the package. It requires **.NET 10**:

```bash
dotnet add package WART-Core
```

**1. Register WART** in `Program.cs`:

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

**2. Choose the endpoints to broadcast.** For a Controller, inherit from `WartControllerJwt`. For Minimal APIs, call `UseWart()`:

```csharp
public class OrdersController(IHubContext<WartHubJwt> hub, ILogger<WartControllerJwt> logger)
    : WartControllerJwt(hub, logger)
{
    [HttpPost]
    public ActionResult<Order> Create(Order order) => Created($"/orders/{order.Id}", order);
}

app.MapGroup("/api/products").UseWart();
```

**3. Connect a client** and listen to `Send`:

```csharp
var connection = new HubConnectionBuilder()
    .WithUrl("https://localhost:5001/warthub", o => o.AccessTokenProvider = () => Task.FromResult(token))
    .WithAutomaticReconnect()
    .Build();

connection.On<string>("Send", json =>
{
    var evt = JsonSerializer.Deserialize<WartEvent>(json)!;
    Console.WriteLine($"{evt.HttpMethod} {evt.HttpPath} → {evt.HttpStatusCode}");
});

await connection.StartAsync();
```

Each client receives a JSON event:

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

To use Cookie authentication, see [Authentication](https://engineering87.github.io/WART/guide/authentication.html). For JavaScript and other clients, see [Clients](https://engineering87.github.io/WART/guide/clients.html). The full list of event fields is in [Events](https://engineering87.github.io/WART/guide/events.html).

## 🎛️ Controlling what is sent

| To | Controllers | Minimal APIs |
|---|---|---|
| Exclude an endpoint | `[ExcludeWart]` | `.ExcludeFromWart()` |
| Broadcast only selected endpoints ([opt-in mode](https://engineering87.github.io/WART/guide/excluding.html#opt-in-mode)) | `[IncludeWart]` | `.IncludeInWart()` |
| Send only to SignalR groups ([groups](https://engineering87.github.io/WART/guide/groups.html)) | `[GroupWart("admin")]` | `.WartGroup("admin")` |
| Redact a property ([sensitive data](https://engineering87.github.io/WART/guide/sensitive-data.html)) | `[WartSensitive]` | `[WartSensitive]` |

Global behaviour is set with `WartOptions`, in code or from `appsettings.json`:

```csharp
builder.Services.Configure<WartOptions>(options =>
{
    options.QueueCapacity = 50_000;                            // default 10,000; the oldest events are dropped when full
    options.EndpointSelection = WartEndpointSelection.OptIn;   // default All
    options.SensitiveKeywords.Add("taxcode");                  // added to the default keywords
});
```

See [Configuration](https://engineering87.github.io/WART/guide/configuration.html) for all options.

## 🔐 Security

WART broadcasts request arguments, responses, paths and client IP addresses, so treat the hub as a sensitive data feed:

- Use an authenticated hub (`HubType.JwtAuthentication` or `HubType.CookieAuthentication`). The unauthenticated hub is obsolete and meant only for local development.
- Every authenticated client receives every event that is not restricted to a group. Exclude the endpoints that handle highly sensitive data.
- Event payloads are never written to logs.

Read the [security checklist](https://engineering87.github.io/WART/guide/security.html) before going to production, and report vulnerabilities as described in the [security policy](https://github.com/engineering87/WART/blob/develop/SECURITY.md).

## 📚 Documentation

| Topic | |
|---|---|
| [Getting started](https://engineering87.github.io/WART/guide/getting-started.html) | Step-by-step setup with Controllers and Minimal APIs |
| [Authentication](https://engineering87.github.io/WART/guide/authentication.html) and [hubs](https://engineering87.github.io/WART/guide/hubs.html) | JWT and Cookie authentication, hub paths, scaling out |
| [Events](https://engineering87.github.io/WART/guide/events.html) and [delivery](https://engineering87.github.io/WART/guide/delivery.html) | Event fields, ordering, retries and queue limits |
| [Troubleshooting](https://engineering87.github.io/WART/guide/troubleshooting.html) | Common problems and how to solve them |
| [Upgrading](https://engineering87.github.io/WART/guide/upgrading.html) | Breaking changes between major versions |

Sample applications: [Controllers](https://github.com/engineering87/WART/tree/develop/src/WART-WebApiRealTime), [Minimal APIs](https://github.com/engineering87/WART/tree/develop/src/WART-MinimalApi) and a [console client](https://github.com/engineering87/WART/tree/develop/src/WART-Client).

## 🤝 Contributing

Contributions are welcome! The [contributing guide](https://github.com/engineering87/WART/blob/develop/CONTRIBUTING.md) explains how to build, test and submit a pull request against `develop`. [Open an issue](https://github.com/engineering87/WART/issues/new/choose) for bugs and suggestions. Everyone participating is expected to follow the [code of conduct](https://github.com/engineering87/WART/blob/develop/CODE_OF_CONDUCT.md).

## 📄 License

WART is available under the [MIT License](https://github.com/engineering87/WART/blob/develop/LICENSE). For any other request, contact francesco.delre[at]protonmail.com.
