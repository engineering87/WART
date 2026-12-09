# Introduction

**WART** (WebAPI Real Time) is a lightweight .NET library that forwards ASP.NET Core Web API calls to a SignalR hub. Each call is captured as a structured event, a <xref:WART_Core.Entity.WartEvent>, and pushed in real time to the clients connected to the hub.

## How it works

```text
 HTTP client                 Your ASP.NET Core application                         SignalR clients
 ───────────     ┌─────────────────────────────────────────────────────────┐     ───────────────
                 │                                                         │
  POST /api/ ───►│ Controller / Minimal API endpoint                       │
  orders         │      │                                                  │
                 │      ▼  WART filter captures request + response         │
  ◄── 200 OK ────│ WartEvent ──► in-memory queue ──► background worker ────┼──► "Send" (JSON)
                 │                                         │               │
                 │                                         ▼               │
                 │                                  SignalR hub /warthub   │
                 └─────────────────────────────────────────────────────────┘
```

1. **Capture.** For controllers, WART overrides `OnActionExecuting` / `OnActionExecuted` in its base controllers. For Minimal APIs, the <xref:WART_Core.Filters.WartEndpointFilter> endpoint filter wraps the handler.
2. **Build the event.** The request arguments and the response value are serialized into a <xref:WART_Core.Entity.WartEvent>, together with HTTP method, path, client address and timestamps.
3. **Enqueue.** The event is written to the <xref:WART_Core.Services.WartEventQueueService>. The HTTP response is returned immediately: sending to SignalR never slows down your API.
4. **Deliver.** A hosted service, <xref:WART_Core.Services.WartEventWorker`1>, reads the queue and invokes the client method `Send` on all clients, or only on the groups requested by the endpoint.

## Key concepts

| Concept | Description |
|---|---|
| **Hub** | The SignalR endpoint clients connect to, by default `/warthub`. WART provides <xref:WART_Core.Hubs.WartHubJwt> and <xref:WART_Core.Hubs.WartHubCookie>. |
| **Hub type** | <xref:WART_Core.Enum.HubType> selects the authentication mode used by the hub. |
| **Event** | A <xref:WART_Core.Entity.WartEvent> describing one API call. Clients receive it as a JSON string. |
| **Group** | A SignalR group. Endpoints decorated with <xref:WART_Core.Filters.GroupWartAttribute> send events only to the clients in those groups. |
| **Selection** | Endpoints decorated with <xref:WART_Core.Filters.ExcludeWartAttribute> never generate events. In opt-in mode, only endpoints decorated with <xref:WART_Core.Filters.IncludeWartAttribute> do. |
| **Options** | <xref:WART_Core.Configuration.WartOptions> configures the queue capacity, the endpoint selection and the redaction of sensitive data. |

## Requirements

| WART | .NET | Notes |
|---|---|---|
| 8.x | .NET 10 | Current version. See [Upgrading to 8.0](upgrading.md). |

## Typical use cases

- Live dashboards that show orders, payments or tickets as soon as they are created.
- Operations and audit consoles that monitor API activity.
- Keeping several open UIs in sync after a write operation, without polling.
- Integration and end-to-end tests that need to observe API traffic.

> [!IMPORTANT]
> WART broadcasts request and response data. Read the [Security](security.md) page before using it with endpoints that handle secrets or personal data.
