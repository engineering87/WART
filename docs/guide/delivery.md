# Delivery semantics

WART decouples your API from SignalR: capturing an event only writes it to an in-memory queue, and a background worker sends it. This page describes what clients can and cannot expect.

## Pipeline

1. The request completes and an event is written to the <xref:WART_Core.Services.WartEventQueueService>.
2. The <xref:WART_Core.Services.WartEventWorker`1> waits until at least one client is connected to the hub.
3. The worker reads the queue in order and sends each event to all clients, or to the groups of the endpoint.

## Guarantees

| Aspect | Behaviour |
|---|---|
| API latency | Not affected: the HTTP response does not wait for the event to be sent. |
| Ordering | Events are sent in the order they were queued. A failed event that is retried is queued again at the end, so it can arrive after later events. |
| No clients connected | Events stay in the queue and are delivered when the first client connects. |
| Queue capacity | **10,000** events by default, configurable with `WartOptions.QueueCapacity` ([Configuration](configuration.md)). When the queue is full, the **oldest** events are dropped. |
| Retries | A failed send is retried up to **5** times with exponential backoff (200 ms, 400 ms, 800 ms, 1.6 s, 3.2 s), then dropped and a warning is logged. |
| Duplicates | Possible when a send to several groups partially fails and is retried. Use `EventId` to de-duplicate. |
| Persistence | None. Events in the queue are lost when the process stops. |
| Clients that reconnect | Receive only events sent after they reconnect. Missed events are not replayed. |
| Scale-out | Per process. See [Scaling out](hubs.md#scaling-out). |

WART is designed for **live notifications**. If every event must be processed, for example for auditing or billing, use the API itself or a durable message broker as the source of truth and use WART for the real-time view.

## Logging

The worker logs under the category `WART_Core.Services.WartEventWorker`:

| Level | Message |
|---|---|
| `Debug` | Worker started/stopped; each event sent, with event id, method and path (never the payload). |
| `Warning` | Event dropped after the maximum number of retries; queue completed. |
| `Error` | A send failed (the exception is included). |

To see sent events during development, enable `Debug` for the category:

```json
{
  "Logging": {
    "LogLevel": {
      "WART_Core": "Debug"
    }
  }
}
```
