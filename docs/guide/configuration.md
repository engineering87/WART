# Configuration

WART works without configuration. To change its behaviour, configure <xref:WART_Core.Configuration.WartOptions> with the standard ASP.NET Core options pattern, after `AddWartMiddleware`:

```csharp
using WART_Core.Configuration;
using WART_Core.Enum;
using WART_Core.Middleware;

builder.Services.AddWartMiddleware(HubType.JwtAuthentication, builder.Configuration["Wart:JwtKey"]!);

builder.Services.Configure<WartOptions>(options =>
{
    options.QueueCapacity = 50_000;
    options.EndpointSelection = WartEndpointSelection.OptIn;
    options.SensitiveKeywords.Add("taxcode");
});
```

## Options

| Option | Default | Description |
|---|---|---|
| `QueueCapacity` | `10000` | Maximum number of events waiting to be sent. When the queue is full the **oldest** events are dropped, so memory stays bounded. Must be at least 1. See [Delivery semantics](delivery.md). |
| `EndpointSelection` | `All` | `All`: every WART endpoint generates events, except excluded ones. `OptIn`: only endpoints marked with `[IncludeWart]` / `IncludeInWart()` do. See [Selecting endpoints](excluding.md). |
| `RedactSensitiveData` | `true` | Replaces the values of sensitive properties with `"***"` in events. See [Sensitive data](sensitive-data.md). |
| `SensitiveKeywords` | see [Sensitive data](sensitive-data.md#how-it-works) | Keywords that identify sensitive property names. |

The options are validated when the application starts: an invalid value, such as `QueueCapacity = 0`, stops the startup with an `OptionsValidationException` that names the option.

## Binding from configuration

The options can be read from `appsettings.json` or any other configuration source:

```json
{
  "Wart": {
    "QueueCapacity": 50000,
    "EndpointSelection": "OptIn"
  }
}
```

```csharp
builder.Services.Configure<WartOptions>(builder.Configuration.GetSection("Wart"));
```

`SensitiveKeywords` is a set that already contains the default keywords. To add keywords, use code as shown above; values bound from configuration are added to the defaults.

## Choosing the queue capacity

Events stay in the queue while no client is connected and while sends are retried. Size it for the longest period without clients you want to cover:

| Traffic | Events per minute | 10,000 events cover |
|---|---|---|
| Low | 100 | about 1.5 hours |
| Medium | 1,000 | 10 minutes |
| High | 10,000 | 1 minute |

Each queued event holds its request and response payloads in memory: with large payloads, prefer a smaller capacity, or exclude the endpoints with large responses.
