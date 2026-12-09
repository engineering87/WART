# Sensitive data

Events contain request arguments and response bodies, which can include passwords, tokens and personal data. WART removes sensitive values from events **before** they are queued, so they never reach the hub, the clients or memory dumps of the queue.

Redaction changes only the events: the API request and response are never modified.

## How it works

Redaction is **enabled by default**. A value is replaced with `"***"` when the name of its property, argument or dictionary key contains one of the sensitive keywords. The comparison ignores case and the separators `_`, `-` and `.`, so the keyword `token` matches `token`, `accessToken`, `refresh_token` and `X-Api-Token`.

Default keywords:

`password`, `passwd`, `secret`, `token`, `apikey`, `authorization`, `cookie`, `credential`, `privatekey`, `connectionstring`, `creditcard`, `cardnumber`, `cvv`, `iban`

A login request such as:

```http
POST /api/auth/login
{ "userName": "mario", "password": "P@ssw0rd!" }
```

with the response `{ "userName": "mario", "accessToken": "eyJhbGciOi...", "expiresIn": 3600 }` produces this event:

```json
{
  "HttpMethod": "POST",
  "HttpPath": "/api/auth/login",
  "JsonRequestPayload": { "login": { "UserName": "mario", "Password": "***" } },
  "JsonResponsePayload": { "UserName": "mario", "AccessToken": "***", "ExpiresIn": 3600 }
}
```

The rules:

- Nested objects, arrays and dictionaries are inspected at any depth.
- When a sensitive property contains an object or an array, the whole value is replaced.
- `null` values stay `null`.
- Matching is by substring, to err on the safe side: `token` also matches `tokenType`. Remove a keyword if it hides values you need.

## Marking properties with `[WartSensitive]`

For values whose names do not reveal that they are sensitive, mark the property or field with `[WartSensitive]`:

```csharp
using WART_Core.Filters;

public class Customer
{
    public string Name { get; set; }

    [WartSensitive]
    public string TaxCode { get; set; }
}

// Records: target the property
public record Payment(decimal Amount, [property: WartSensitive] string AccountNumber);
```

Properties marked with `[WartSensitive]` are **always** redacted, even when keyword redaction is disabled.

## Configuring the keywords

Configure `WartOptions` with the standard options pattern:

```csharp
using WART_Core.Configuration;

builder.Services.AddWartMiddleware(HubType.JwtAuthentication, tokenKey);

builder.Services.Configure<WartOptions>(options =>
{
    // Add keywords for your domain
    options.SensitiveKeywords.Add("taxcode");
    options.SensitiveKeywords.Add("birthdate");

    // Remove a default keyword that hides values you need
    options.SensitiveKeywords.Remove("token");
});
```

| Option | Default | Description |
|---|---|---|
| `RedactSensitiveData` | `true` | Enables keyword-based redaction. `[WartSensitive]` properties are redacted anyway. |
| `SensitiveKeywords` | `WartOptions.DefaultSensitiveKeywords` | Keywords that identify sensitive names. |

To disable keyword-based redaction entirely:

```csharp
builder.Services.Configure<WartOptions>(options => options.RedactSensitiveData = false);
```

## Redaction or exclusion?

| Need | Use |
|---|---|
| Clients must know the call happened, without the secret values | Redaction (default), `[WartSensitive]` |
| The endpoint must not produce events at all | [`[ExcludeWart]` / `ExcludeFromWart()`](excluding.md) |
| Only some users may see the data | Exclude the endpoint and publish tailored notifications yourself ([Groups](groups.md#rules)) |

Redaction is based on names: it cannot recognize sensitive data in free text, such as a password inside a `Description` field. For endpoints that handle highly sensitive data, prefer exclusion.
