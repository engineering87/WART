# Groups

By default every event is sent to every connected client. Groups restrict the events of an endpoint to the clients that joined one or more [SignalR groups](https://learn.microsoft.com/aspnet/core/signalr/groups).

## Server: target groups

**Controllers** — decorate the action or the controller with <xref:WART_Core.Filters.GroupWartAttribute>:

```csharp
[HttpPost]
[GroupWart("orders", "managers")]
public ActionResult<Order> Create(Order order) => _orders.Create(order);
```

**Minimal APIs** — use `WartGroup()`:

```csharp
app.MapPost("/api/orders", (Order order) => Results.Ok(order))
   .UseWart()
   .WartGroup("orders", "managers");
```

The event is sent once to each listed group. Group names are case-sensitive; blank names and duplicates are ignored.

> [!IMPORTANT]
> List all the groups in **one** attribute. When several `[GroupWart]` attributes apply to the same action (for example one on the controller and one on the action), only the first one is used.

## Client: join a group

Clients join a group when they connect, with the `WartGroup` query string parameter:

```csharp
var connection = new HubConnectionBuilder()
    .WithUrl("https://localhost:5001/warthub?WartGroup=orders", options =>
    {
        options.AccessTokenProvider = () => Task.FromResult<string?>(token);
    })
    .Build();
```

```javascript
const connection = new signalR.HubConnectionBuilder()
  .withUrl("/warthub?WartGroup=orders", { accessTokenFactory: () => token })
  .build();
```

A client belongs to at most one group per connection. To listen to several groups, open one connection per group.

## Rules

- Only **authenticated** connections (JWT or Cookie hubs) can join a group. On the anonymous hub the `WartGroup` parameter is ignored and a warning is logged.
- Endpoints without `[GroupWart]` are broadcast to **all** clients, including clients that joined a group.
- Any authenticated client can join any group. Groups are a routing mechanism, **not an authorization boundary**: do not rely on them to hide data from authenticated users. Use [exclusion](excluding.md) for data that no client should receive.
