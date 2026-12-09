# Hub configuration

## Hub paths

By default the hub is mapped at `/warthub`. The `UseWartMiddleware` overloads let you choose one or more paths:

```csharp
// Custom path: /realtime
app.UseWartMiddleware("realtime", HubType.JwtAuthentication);

// Several paths for the same hub
app.UseWartMiddleware(new[] { "orders", "products", "notifications" }, HubType.JwtAuthentication);
```

Leading and trailing slashes are ignored and duplicates are removed. All the paths map the **same hub**: a client connected to `/orders` receives the same events as a client connected to `/products`. To split traffic by topic, use [groups](groups.md).

> [!NOTE]
> Use a single hub type per application. The event queue is shared, so registering both a JWT and a Cookie hub would deliver each event through only one of them.

## What the extension methods configure

### `AddWartMiddleware`

| Service | Configuration |
|---|---|
| Authentication | JWT bearer or cookie scheme, depending on the hub type ([Authentication](authentication.md)). |
| SignalR | Handshake timeout 15 s, keep-alive 15 s, client timeout 30 s. Detailed errors only in the `Development` environment. |
| Event queue | <xref:WART_Core.Services.WartEventQueueService>, singleton, bounded to `WartOptions.QueueCapacity` events (10,000 by default). |
| Worker | <xref:WART_Core.Services.WartEventWorker`1> hosted service for the selected hub. |
| Response compression | Brotli and Gzip (fastest level), HTTPS included. |
| Forwarded headers | `X-Forwarded-For` and `X-Forwarded-Proto`. |
| Logging | Console logger. |

### `UseWartMiddleware`

Adds, in this order: forwarded headers, response compression, routing, authentication and authorization (for JWT and Cookie hubs), then maps the hub and, when the application registered them with `AddControllers()`, the controllers.

Because it calls `UseRouting` and maps the endpoints itself, call `UseWartMiddleware` **after** middleware that must run first (exception handler, HTTPS redirection, static files, CORS) and before `app.Run()`:

```csharp
var app = builder.Build();

app.UseExceptionHandler("/error");
app.UseHttpsRedirection();
app.UseCors();                                        // default policy, see Clients

app.UseWartMiddleware(HubType.JwtAuthentication);

app.MapPost("/api/orders", (Order o) => Results.Ok(o)).UseWart();
app.Run();
```

Minimal API endpoints can be mapped before or after `UseWartMiddleware`.

## Forwarded headers

`RemoteAddress` in each event is the client IP address. Behind a reverse proxy or load balancer, WART reads `X-Forwarded-For`. By default ASP.NET Core trusts these headers only from the loopback address; when the proxy runs on another host, add it to the known proxies or networks:

```csharp
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.KnownProxies.Add(IPAddress.Parse("10.0.0.10"));
});
```

## Scaling out

The queue and the connection tracking are **per process**. With several instances of the application, each instance sends its own events to the clients connected to it. To reach every client from every instance, configure a SignalR backplane, for example [Azure SignalR Service](https://learn.microsoft.com/azure/azure-signalr/) or [Redis](https://learn.microsoft.com/aspnet/core/signalr/redis-backplane).
