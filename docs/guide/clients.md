# Clients

WART uses the standard SignalR protocol, so any [SignalR client](https://learn.microsoft.com/aspnet/core/signalr/client-features) can receive events. Clients subscribe to the hub method **`Send`**, which receives the event as a JSON string (see [The WartEvent payload](events.md)).

## .NET

```bash
dotnet add package Microsoft.AspNetCore.SignalR.Client
```

```csharp
using Microsoft.AspNetCore.SignalR.Client;

var connection = new HubConnectionBuilder()
    .WithUrl("https://localhost:5001/warthub", options =>
    {
        // Called for every connection attempt: return a fresh, non-expired token.
        options.AccessTokenProvider = () => Task.FromResult<string?>(tokenService.GetToken());
    })
    .WithAutomaticReconnect()
    .Build();

connection.On<string>("Send", json =>
{
    Console.WriteLine(json);
});

connection.Reconnected += connectionId =>
{
    Console.WriteLine("Reconnected: events sent while disconnected were missed.");
    return Task.CompletedTask;
};

await connection.StartAsync();
```

A complete console client with JWT, Cookie and anonymous modes is available in [`src/WART-Client`](https://github.com/engineering87/WART/tree/develop/src/WART-Client).

## JavaScript / TypeScript

```bash
npm install @microsoft/signalr
```

```javascript
import * as signalR from "@microsoft/signalr";

const connection = new signalR.HubConnectionBuilder()
  .withUrl("https://api.example.com/warthub", {
    accessTokenFactory: () => getToken()
  })
  .withAutomaticReconnect()
  .build();

connection.on("Send", json => {
  const wartEvent = JSON.parse(json);
  console.log(`${wartEvent.HttpMethod} ${wartEvent.HttpPath}`, wartEvent.JsonResponsePayload);
});

await connection.start();
```

With the Cookie hub, omit `accessTokenFactory`: the browser sends the authentication cookie automatically when the page and the hub are on the same origin.

### Cross-origin browser clients

When the page is served from a different origin than the API, enable CORS with credentials for the client origin, and add it before `UseWartMiddleware`:

```csharp
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins("https://dashboard.example.com")
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

var app = builder.Build();
app.UseCors();
app.UseWartMiddleware(HubType.JwtAuthentication);
```

## Joining a group

Add the `WartGroup` query string parameter to the hub URL. See [Groups](groups.md).

```text
https://api.example.com/warthub?WartGroup=orders
```

## Other platforms

Official SignalR clients are also available for [Java](https://learn.microsoft.com/aspnet/core/signalr/java-client) and community clients exist for Swift, Python and other languages. Configure them with the hub URL, the bearer token and a handler for the `Send` method.
