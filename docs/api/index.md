# API reference

This section documents the public API of the `WART-Core` package, generated from the source code.

| Namespace | Contents |
|---|---|
| <xref:WART_Core.Middleware> | `AddWartMiddleware`, `UseWartMiddleware` and the Minimal API extensions (`UseWart`, `ExcludeFromWart`, `WartGroup`). |
| <xref:WART_Core.Controllers> | Base controllers: `WartControllerJwt`, `WartControllerCookie`. |
| <xref:WART_Core.Hubs> | SignalR hubs: `WartHubJwt`, `WartHubCookie`. |
| <xref:WART_Core.Filters> | `ExcludeWartAttribute`, `GroupWartAttribute`, `WartEndpointFilter`. |
| <xref:WART_Core.Entity> | `WartEvent`, the event sent to clients. |
| <xref:WART_Core.Enum> | `HubType`. |
| <xref:WART_Core.Authentication.JWT> | JWT configuration (`AddJwtMiddleware`). |
| <xref:WART_Core.Authentication.Cookie> | Cookie configuration (`AddCookieMiddleware`). |
| <xref:WART_Core.Services> | Event queue and background worker. |

For guides and examples, see the [Guide](../guide/introduction.md).
