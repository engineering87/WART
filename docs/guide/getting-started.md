# Getting started

This guide creates an API whose calls are broadcast to a JWT-protected SignalR hub, then connects a client to receive them.

## 1. Install the package

```bash
dotnet add package WART-Core
```

WART 8.x requires .NET 10.

## 2. Configure the signing key

The hub uses JWT bearer authentication with a symmetric key (HMAC-SHA256) of **at least 32 bytes**. Never hard-code it; during development store it with [user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets):

```bash
dotnet user-secrets init
dotnet user-secrets set "Wart:JwtKey" "<a random string of at least 32 characters>"
```

In production, read it from environment variables or a secret store such as Azure Key Vault.

## 3. Register WART

```csharp
using WART_Core.Enum;
using WART_Core.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddWartMiddleware(HubType.JwtAuthentication, builder.Configuration["Wart:JwtKey"]!);

var app = builder.Build();

// Adds routing, authentication and authorization, maps controllers and the hub at /warthub.
app.UseWartMiddleware(HubType.JwtAuthentication);

app.Run();
```

<xref:WART_Core.Middleware.WartServiceCollectionExtension.AddWartMiddleware*> registers SignalR, JWT authentication, the event queue and the background worker. <xref:WART_Core.Middleware.WartApplicationBuilderExtension.UseWartMiddleware*> configures the request pipeline and maps the hub.

## 4. Broadcast API calls

### With controllers

Inherit from <xref:WART_Core.Controllers.WartControllerJwt>:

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

    [HttpPost]
    public ActionResult<Order> Create(Order order) => order;
}
```

### With Minimal APIs

Add `.UseWart()` to the endpoint:

```csharp
app.MapPost("/api/orders", (Order order) => Results.Ok(order))
   .UseWart();
```

## 5. Receive events

Create a console app and add the SignalR client:

```bash
dotnet add package Microsoft.AspNetCore.SignalR.Client
```

```csharp
using Microsoft.AspNetCore.SignalR.Client;

var connection = new HubConnectionBuilder()
    .WithUrl("https://localhost:5001/warthub", options =>
    {
        options.AccessTokenProvider = () => Task.FromResult<string?>(GetJwtToken());
    })
    .WithAutomaticReconnect()
    .Build();

connection.On<string>("Send", json => Console.WriteLine(json));

await connection.StartAsync();
Console.ReadLine();
```

`GetJwtToken()` returns a token signed with the same key, with an expiration (`exp`) claim. See [Clients](clients.md) for complete .NET and JavaScript examples, including token generation.

Call `POST /api/orders` and the client prints the event.

## Next steps

- [Controllers](controllers.md) and [Minimal APIs](minimal-apis.md): what is captured and how.
- [Authentication](authentication.md): JWT options and Cookie authentication.
- [The WartEvent payload](events.md): the event format.
- [Security](security.md): recommendations for production.
- Sample projects in the repository: [controllers](https://github.com/engineering87/WART/tree/develop/src/WART-WebApiRealTime), [Minimal APIs](https://github.com/engineering87/WART/tree/develop/src/WART-MinimalApi) and a [console client](https://github.com/engineering87/WART/tree/develop/src/WART-Client).
