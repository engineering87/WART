# Authentication

The hub type selects how clients authenticate when they connect to the hub. Use the same <xref:WART_Core.Enum.HubType> value in `AddWartMiddleware` and `UseWartMiddleware`.

| Hub type | Hub | Base controller | Use when |
|---|---|---|---|
| `JwtAuthentication` | <xref:WART_Core.Hubs.WartHubJwt> | <xref:WART_Core.Controllers.WartControllerJwt> | Clients are services, SPAs or mobile apps that hold a bearer token. |
| `CookieAuthentication` | <xref:WART_Core.Hubs.WartHubCookie> | <xref:WART_Core.Controllers.WartControllerCookie> | Clients are browser pages served by the same application, with a login session. |
| `NoAuthentication` | <xref:WART_Core.Hubs.WartHub> | <xref:WART_Core.Controllers.WartController> | ⚠️ Obsolete. Local experiments only: any client can read every event. |

> [!NOTE]
> The authentication mode protects the **hub connection**. It does not protect your API endpoints: use `[Authorize]` or `RequireAuthorization()` for them as usual.

## JWT authentication

```csharp
builder.Services.AddWartMiddleware(HubType.JwtAuthentication, builder.Configuration["Wart:JwtKey"]!);
// ...
app.UseWartMiddleware(HubType.JwtAuthentication);
```

### Validation rules

| Rule | Behaviour |
|---|---|
| Signing key | Symmetric key, HMAC-SHA256, **at least 32 bytes**. Shorter keys throw `ArgumentException` at startup. |
| Signature | Always validated against the configured key. |
| Expiration (`exp`) | Required. Expired tokens are rejected, with no clock skew. |
| Not before (`nbf`) | Validated when present. |
| Issuer / audience | Validated only when configured (see below). |
| Error details | Not returned to the client (`WWW-Authenticate` carries no description). |

### Issuer and audience

`AddWartMiddleware` does not expose issuer and audience. To validate them, call <xref:WART_Core.Authentication.JWT.JwtServiceCollectionExtension.AddJwtMiddleware*> directly; it registers the same services as `AddWartMiddleware(HubType.JwtAuthentication, ...)`:

```csharp
using WART_Core.Authentication.JWT;

builder.Services.AddJwtMiddleware(
    builder.Configuration["Wart:JwtKey"]!,
    validIssuer: "https://auth.example.com",
    validAudience: "wart-clients");

// ...
app.UseWartMiddleware(HubType.JwtAuthentication);
```

### Sending the token

| Transport | How the token is sent |
|---|---|
| Any | `Authorization: Bearer <token>` header (used by the .NET client when possible). |
| WebSockets, Server-Sent Events | `access_token` query string parameter, because browsers cannot set headers on these requests. |

The SignalR clients handle this automatically when you set `AccessTokenProvider` (.NET) or `accessTokenFactory` (JavaScript).

The `access_token` query parameter is accepted **only for hub requests**. Regular API calls must use the `Authorization` header, so that tokens do not end up in URLs, logs and browser history.

### Creating tokens

Tokens are usually issued by your identity provider. For tests and internal tools you can create one with the key:

```csharp
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

static string CreateToken(string key, string userName) =>
    new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Subject = new ClaimsIdentity([new Claim(ClaimTypes.Name, userName)]),
        Expires = DateTime.UtcNow.AddHours(1),
        SigningCredentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            SecurityAlgorithms.HmacSha256)
    });
```

## Cookie authentication

```csharp
builder.Services.AddWartMiddleware(HubType.CookieAuthentication);
// ...
app.UseWartMiddleware(HubType.CookieAuthentication);
```

WART registers a cookie authentication scheme with these settings:

| Setting | Value |
|---|---|
| Scheme name | `WartCookieAuth` |
| Cookie name | `WART.AuthCookie` |
| Lifetime | 1 hour, sliding expiration |
| Login path | `/Account/Login` |
| Access denied path | `/Account/AccessDenied` |

Your application signs users in with that scheme:

```csharp
app.MapPost("/account/login", async (LoginRequest request, HttpContext http, IUserService users) =>
{
    if (!await users.ValidateAsync(request.UserName, request.Password))
        return Results.Unauthorized();

    var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, request.UserName)], "WartCookieAuth");
    await http.SignInAsync("WartCookieAuth", new ClaimsPrincipal(identity));
    return Results.Ok();
});
```

To change the login and access-denied paths, call <xref:WART_Core.Authentication.Cookie.CookieServiceCollectionExtension.AddCookieMiddleware*> directly instead of `AddWartMiddleware`:

```csharp
using WART_Core.Authentication.Cookie;

builder.Services.AddCookieMiddleware(loginPath: "/login", accessDeniedPath: "/forbidden");
```

> [!WARNING]
> Cookie authentication uses ASP.NET Core Data Protection. WART persists the keys to a `keys` folder next to the application binaries. In containers or multi-instance deployments, configure a shared and protected key store, otherwise cookies become invalid after a restart or on another instance.

## No authentication (obsolete)

`HubType.NoAuthentication`, and the `AddWartMiddleware()` / `UseWartMiddleware()` overloads without a hub type, map an anonymous hub. They are marked `[Obsolete]` because any network client can connect and receive every request and response. Group subscriptions are disabled on this hub.

An undefined `HubType` value, for example `(HubType)99`, throws `ArgumentOutOfRangeException` at startup instead of falling back to the anonymous hub.
