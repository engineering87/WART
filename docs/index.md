---
_layout: landing
title: Home
---

<div class="wart-hero">
  <img class="wart-hero-logo wart-light" src="../assets/wart-logo.svg" alt="WART - WebAPI Real Time">
  <img class="wart-hero-logo wart-dark" src="../assets/wart-logo-dark.svg" alt="WART - WebAPI Real Time">
  <p class="wart-tagline">Turn your ASP.NET Core Web API calls into real-time SignalR events.</p>
  <p class="wart-actions">
    <a class="btn btn-primary btn-lg" href="guide/getting-started.md">Get started</a>
    <a class="btn btn-outline-secondary btn-lg" href="api/index.md">API reference</a>
  </p>
</div>

```bash
dotnet add package WART-Core
```

## Why WART?

Dashboards, audit consoles, monitoring tools and collaborative UIs often need to know, **as it happens**, that an API was called and what it returned. WART does this with one base class or one endpoint filter: every API call becomes a structured event that is pushed to connected SignalR clients, without changing your business logic.

<div class="row row-cols-1 row-cols-md-3 g-4 wart-features">
  <div class="col"><div class="card h-100"><div class="card-body">
    <h3 class="h5 card-title">Controllers and Minimal APIs</h3>
    <p class="card-text">Inherit from <code>WartControllerJwt</code> or add <code>.UseWart()</code> to an endpoint or route group.</p>
  </div></div></div>
  <div class="col"><div class="card h-100"><div class="card-body">
    <h3 class="h5 card-title">Secure by default</h3>
    <p class="card-text">Hubs are protected with JWT or Cookie authentication; sensitive values are redacted from events and payloads are never written to logs.</p>
  </div></div></div>
  <div class="col"><div class="card h-100"><div class="card-body">
    <h3 class="h5 card-title">Non-blocking delivery</h3>
    <p class="card-text">Events are queued and sent by a background worker, so API responses are never delayed by SignalR.</p>
  </div></div></div>
  <div class="col"><div class="card h-100"><div class="card-body">
    <h3 class="h5 card-title">Targeted dispatching</h3>
    <p class="card-text">Send events to specific SignalR groups with <code>[GroupWart]</code>, opt endpoints out with <code>[ExcludeWart]</code>, or broadcast only the endpoints you opt in.</p>
  </div></div></div>
  <div class="col"><div class="card h-100"><div class="card-body">
    <h3 class="h5 card-title">Rich, typed events</h3>
    <p class="card-text">Each <code>WartEvent</code> carries method, path, status code, client address, timestamps, request and response.</p>
  </div></div></div>
  <div class="col"><div class="card h-100"><div class="card-body">
    <h3 class="h5 card-title">Any SignalR client</h3>
    <p class="card-text">Consume events from .NET, JavaScript/TypeScript, Java, Swift or any other SignalR client.</p>
  </div></div></div>
</div>

## At a glance

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddWartMiddleware(HubType.JwtAuthentication, builder.Configuration["Wart:JwtKey"]!);

var app = builder.Build();
app.UseWartMiddleware(HubType.JwtAuthentication);   // hub at /warthub

app.MapPost("/api/orders", (Order order) => Results.Ok(order))
   .UseWart();                                      // every call is broadcast

app.Run();
```

Every connected client receives:

```json
{
  "EventId": "3f9b6f0e-2c1e-4d3c-9a57-0c2a6a3f6b21",
  "HttpMethod": "POST",
  "HttpPath": "/api/orders",
  "JsonRequestPayload": { "order": { "id": 42, "item": "book" } },
  "JsonResponsePayload": { "id": 42, "item": "book" }
}
```

Continue with the [Getting started](guide/getting-started.md) guide.
