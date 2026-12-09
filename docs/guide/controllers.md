# Controllers

To broadcast the actions of an MVC/Web API controller, inherit from the WART base controller that matches the hub type:

| Hub type | Base controller | Hub context |
|---|---|---|
| `HubType.JwtAuthentication` | <xref:WART_Core.Controllers.WartControllerJwt> | `IHubContext<WartHubJwt>` |
| `HubType.CookieAuthentication` | <xref:WART_Core.Controllers.WartControllerCookie> | `IHubContext<WartHubCookie>` |

```csharp
[ApiController]
[Route("api/[controller]")]
public class OrdersController : WartControllerJwt
{
    private readonly IOrderService _orders;

    public OrdersController(
        IHubContext<WartHubJwt> hubContext,
        ILogger<WartControllerJwt> logger,
        IOrderService orders)
        : base(hubContext, logger)
    {
        _orders = orders;
    }

    [HttpGet("{id}")]
    public ActionResult<Order> Get(int id) => _orders.Find(id) is { } order ? order : NotFound();

    [HttpPost]
    public async Task<ActionResult<Order>> Create(Order order, CancellationToken cancellationToken)
        => await _orders.CreateAsync(order, cancellationToken);
}
```

## What generates an event

An event is generated when the action completes and its result is an `ObjectResult`, that is, a result that carries a value:

| Action returns | Event |
|---|---|
| `T` or `ActionResult<T>` with a value | ✅ |
| `Ok(value)`, `Created(...)`, `BadRequest(value)`, `NotFound(value)` | ✅ |
| `NoContent()`, `Ok()`, `NotFound()` (no value), `StatusCode(500)` | ❌ |
| `File(...)`, `Redirect(...)`, views | ❌ |
| An unhandled exception | ❌ |

The event's `HttpMethod` and `HttpPath` are the request method and path; `HttpStatusCode` is the status code of the result (for example `201` for `Created(...)`, `404` for `NotFound(value)`); `RemoteAddress` is the client IP address (honouring `X-Forwarded-For`, see [Hub configuration](hubs.md#forwarded-headers)).

## What is captured

**Request** (`JsonRequestPayload`) is a JSON object with one property per action argument, keyed by parameter name:

```json
{ "id": 42, "order": { "item": "book", "quantity": 1 } }
```

The following arguments are never included:

- parameters bound from dependency injection (`[FromServices]`);
- special values such as `CancellationToken` and `HttpContext`;
- uploaded files (`IFormFile`, `IFormFileCollection`) and streams.

If a single argument cannot be serialized it is skipped, while the other arguments are still recorded. Object graphs with cycles are serialized ignoring the cycles.

**Response** (`JsonResponsePayload`) is the JSON serialization of the result value.

## Controlling events

- Decorate an action or a whole controller with <xref:WART_Core.Filters.ExcludeWartAttribute> to suppress its events, or, in [opt-in mode](excluding.md#opt-in-mode), with <xref:WART_Core.Filters.IncludeWartAttribute> to enable them. See [Selecting endpoints](excluding.md).
- Decorate an action or a controller with <xref:WART_Core.Filters.GroupWartAttribute> to deliver events only to specific SignalR groups. See [Groups](groups.md).

## Controllers that do not broadcast

Controllers that inherit from the plain `ControllerBase` are not affected by WART. You can mix both kinds in the same application.

> [!NOTE]
> WART secures the **hub**, not your API. Protect API endpoints as usual, for example with `[Authorize]`.
