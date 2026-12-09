# The WartEvent payload

Each API call is described by a <xref:WART_Core.Entity.WartEvent>. Clients receive it on the hub method **`Send`**, as a JSON string:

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

## Fields

| Field | Type | Description |
|---|---|---|
| `EventId` | `Guid` | Unique identifier of the event. Use it to de-duplicate events. |
| `TimeStamp` | `DateTime` | Creation time in the server's local time zone, with offset. |
| `UtcTimeStamp` | `DateTime` | Creation time in UTC. Prefer it for storage and comparisons. |
| `HttpMethod` | `string` | HTTP method, e.g. `GET`, `POST`. |
| `HttpPath` | `string` | Request path, e.g. `/api/orders/42` (without query string). |
| `HttpStatusCode` | `int` | Response status code, e.g. `200`, `201`, `404`. |
| `RemoteAddress` | `string` | Client IP address. See [forwarded headers](hubs.md#forwarded-headers). |
| `JsonRequestPayload` | JSON | Request arguments, one property per parameter. See [Controllers](controllers.md#what-is-captured) and [Minimal APIs](minimal-apis.md#what-is-captured). |
| `JsonResponsePayload` | JSON | The response value. |
| `ExtraInfo` | `string` | Reserved for additional information; currently empty. |

`JsonRequestPayload` and `JsonResponsePayload` are embedded as JSON objects or arrays, not as escaped strings. Property names are PascalCase, as in your C# types; `null` properties are omitted. Sensitive values, such as passwords and tokens, are replaced with `"***"` ([Sensitive data](sensitive-data.md)).

## Reading events in .NET

Reference the `WART-Core` package in the client to deserialize the JSON into a `WartEvent`, then read the payloads as typed objects with <xref:WART_Core.Entity.WartEvent.GetRequestObject*> and <xref:WART_Core.Entity.WartEvent.GetResponseObject*>:

```csharp
using System.Text.Json;
using WART_Core.Entity;

connection.On<string>("Send", json =>
{
    var wartEvent = JsonSerializer.Deserialize<WartEvent>(json)!;

    if (wartEvent.HttpMethod == "POST" && wartEvent.HttpPath == "/api/orders")
    {
        var order = wartEvent.GetResponseObject<Order>();
        Console.WriteLine($"New order {order?.Id}");
    }
});
```

If you prefer not to reference WART in the client, deserialize into your own type or into a `JsonDocument`.

## Reading events in JavaScript

```javascript
connection.on("Send", json => {
  const wartEvent = JSON.parse(json);
  console.log(wartEvent.HttpMethod, wartEvent.HttpPath, wartEvent.JsonResponsePayload);
});
```

## Size of the events

Events contain the full request and response, and each event is sent to every client in its audience. For endpoints that return large bodies (lists, reports, files encoded as JSON), consider [excluding them](excluding.md) or returning a smaller DTO.
