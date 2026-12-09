// (c) 2026 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE for details)
using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using WART_Core.Controllers;
using WART_Core.Enum;
using WART_Core.Filters;
using WART_Core.Hubs;
using WART_Core.Middleware;

#pragma warning disable CS0618 // HubType.NoAuthentication is obsolete but still supported and tested

namespace WART_Tests.EndToEnd
{
    /// <summary>
    /// Starts a real WART application on an in-memory test server and connects SignalR clients to it,
    /// so tests exercise the whole path: API call, event capture, queue, worker, hub and client.
    /// </summary>
    internal sealed class WartTestHost : IAsyncDisposable
    {
        public const string TokenKey = "e2e-test-key-of-at-least-32-bytes!!";
        public const string CookieLoginPath = "/e2e/login";

        private readonly WebApplication _app;
        private readonly List<HubConnection> _connections = [];

        private WartTestHost(WebApplication app) => _app = app;

        public TestServer Server => (TestServer)_app.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>();

        public HttpClient CreateClient() => Server.CreateClient();

        /// <summary>
        /// Starts a test application with the given hub type, mapping test controllers and Minimal API endpoints.
        /// </summary>
        /// <param name="hubType">The WART hub type.</param>
        /// <param name="useWart">Optional custom WART pipeline configuration; defaults to UseWartMiddleware(hubType).</param>
        /// <param name="configureServices">Optional additional service configuration.</param>
        /// <param name="addControllers">When false, MVC is not registered (Minimal API only application).</param>
        public static async Task<WartTestHost> StartAsync(HubType hubType, Action<WebApplication>? useWart = null,
            Action<IServiceCollection>? configureServices = null, bool addControllers = true)
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
            builder.WebHost.UseTestServer();
            builder.Logging.ClearProviders();

            builder.Services.AddWartMiddleware(hubType, hubType == HubType.JwtAuthentication ? TokenKey : "");
            configureServices?.Invoke(builder.Services);
            if (addControllers)
            {
                builder.Services.AddControllers()
                    .ConfigureApplicationPartManager(manager =>
                    {
                        // Only the controllers defined in this file.
                        manager.ApplicationParts.Clear();
                        manager.ApplicationParts.Add(new AssemblyPart(typeof(WartTestHost).Assembly));
                        manager.FeatureProviders.Add(new OnlyTypesFeatureProvider(
                            typeof(E2eNoAuthController), typeof(E2eJwtController), typeof(E2eCookieController)));
                    });
            }

            var app = builder.Build();

            if (useWart is null)
                app.UseWartMiddleware(hubType);
            else
                useWart(app);

            // Minimal API endpoints (mapped after UseWartMiddleware, which calls UseRouting).
            var api = app.MapGroup("/min").UseWart();
            api.MapGet("/ping", () => Results.Ok(new { pong = true }));
            api.MapGet("/excluded", () => Results.Ok()).ExcludeFromWart();
            api.MapGet("/group", () => Results.Ok()).WartGroup("team");
            api.MapPost("/customers", (E2eCustomer customer) => Results.Ok(customer));
            api.MapPost("/created", () => Results.Created("/min/created/1", new { id = 1 }));
            api.MapGet("/plain", () => new { plain = true });
            api.MapGet("/included", () => Results.Ok("included")).IncludeInWart();
            api.MapGet("/included-and-excluded", () => Results.Ok()).IncludeInWart().ExcludeFromWart();

            // Cookie sign-in endpoint used by cookie hub tests.
            app.MapPost(CookieLoginPath, async (HttpContext ctx) =>
            {
                var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, "cookie-user")], "WartCookieAuth");
                await ctx.SignInAsync("WartCookieAuth", new ClaimsPrincipal(identity));
                return Results.Ok();
            });

            await app.StartAsync();
            return new WartTestHost(app);
        }

        public static string CreateJwt()
        {
            var handler = new JsonWebTokenHandler();
            return handler.CreateToken(new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity([new Claim(ClaimTypes.Name, "jwt-user")]),
                NotBefore = DateTime.UtcNow.AddMinutes(-1),
                Expires = DateTime.UtcNow.AddMinutes(10),
                SigningCredentials = new SigningCredentials(
                    new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TokenKey)), SecurityAlgorithms.HmacSha256)
            });
        }

        /// <summary>
        /// Signs in with the cookie scheme and returns the "Cookie" request header value.
        /// </summary>
        public async Task<string> LoginWithCookieAsync()
        {
            var response = await CreateClient().PostAsync(CookieLoginPath, null);
            response.EnsureSuccessStatusCode();
            var setCookie = response.Headers.GetValues("Set-Cookie").First();
            return setCookie.Split(';')[0];
        }

        /// <summary>
        /// Connects a SignalR client to the hub at <paramref name="hubPath"/> and records the received events.
        /// </summary>
        public async Task<EventRecorder> ConnectAsync(string hubPath = "/warthub", string? accessToken = null,
            string? cookie = null, string? group = null)
        {
            var url = new Uri(Server.BaseAddress, hubPath + (group is null ? "" : "?WartGroup=" + group));
            var connection = new HubConnectionBuilder()
                .WithUrl(url, options =>
                {
                    options.HttpMessageHandlerFactory = _ => Server.CreateHandler();
                    options.Transports = HttpTransportType.LongPolling;
                    if (accessToken is not null)
                        options.AccessTokenProvider = () => Task.FromResult<string?>(accessToken);
                    if (cookie is not null)
                        options.Headers["Cookie"] = cookie;
                })
                .Build();

            var recorder = new EventRecorder();
            connection.On<string>("Send", recorder.Add);
            await connection.StartAsync();
            _connections.Add(connection);
            return recorder;
        }

        public async ValueTask DisposeAsync()
        {
            foreach (var connection in _connections)
                await connection.DisposeAsync();
            await _app.StopAsync();
            await _app.DisposeAsync();
        }

        private sealed class OnlyTypesFeatureProvider(params Type[] allowed) : IApplicationFeatureProvider<Microsoft.AspNetCore.Mvc.Controllers.ControllerFeature>
        {
            public void PopulateFeature(IEnumerable<ApplicationPart> parts, Microsoft.AspNetCore.Mvc.Controllers.ControllerFeature feature)
            {
                foreach (var controller in feature.Controllers.ToList())
                {
                    if (!allowed.Contains(controller.AsType()))
                        feature.Controllers.Remove(controller);
                }
            }
        }
    }

    /// <summary>
    /// Collects the events received by a SignalR client.
    /// </summary>
    internal sealed class EventRecorder
    {
        private readonly ConcurrentQueue<string> _events = new();
        private readonly SemaphoreSlim _signal = new(0);

        public void Add(string json)
        {
            _events.Enqueue(json);
            _signal.Release();
        }

        /// <summary>Waits for the next event and returns its JSON payload.</summary>
        public async Task<string> NextAsync(TimeSpan? timeout = null)
        {
            if (!await _signal.WaitAsync(timeout ?? TimeSpan.FromSeconds(15)))
                throw new TimeoutException("No WART event received.");
            _events.TryDequeue(out var json);
            return json!;
        }

        /// <summary>True when an event arrives within <paramref name="timeout"/>.</summary>
        public async Task<bool> ReceivesAnyAsync(TimeSpan timeout) => await _signal.WaitAsync(timeout);
    }

    [ApiController]
    [Route("e2e/noauth")]
    public sealed class E2eNoAuthController(IHubContext<WartHub> hub, ILogger<WartController> logger)
        : WartController(hub, logger)
    {
        [HttpGet("missing")]
        public IActionResult Missing() => NotFound(new { error = "not found" });

        [HttpGet("included")]
        [IncludeWart]
        public IActionResult Included() => Ok("included");

        [HttpGet("ping/{id}")]
        public IActionResult Ping(int id, [FromQuery] string? tag) => Ok(new { id, tag });

        [HttpGet("excluded")]
        [ExcludeWart]
        public IActionResult Excluded() => Ok("excluded");

        [HttpGet("group")]
        [GroupWart("team")]
        public IActionResult Group() => Ok("grouped");
    }

    [ApiController]
    [Route("e2e/jwt")]
    public sealed class E2eJwtController(IHubContext<WartHubJwt> hub, ILogger<WartControllerJwt> logger)
        : WartControllerJwt(hub, logger)
    {
        [HttpPost("login")]
        public IActionResult Login([FromBody] E2eLogin login) =>
            Ok(new { login.UserName, AccessToken = "issued-token", ExpiresIn = 3600 });

        [HttpPost("items")]
        public IActionResult Create([FromBody] E2eItem item) => Created($"/e2e/jwt/items/{item.Id}", item);

        [HttpGet("group")]
        [GroupWart("team", " team ", "")]
        public IActionResult Group() => Ok("grouped");
    }

    [ApiController]
    [Route("e2e/cookie")]
    public sealed class E2eCookieController(IHubContext<WartHubCookie> hub, ILogger<WartControllerCookie> logger)
        : WartControllerCookie(hub, logger)
    {
        [HttpGet("ping")]
        public IActionResult Ping() => Ok("pong");
    }

    public sealed record E2eItem(int Id, string Name);

    public sealed record E2eLogin(string UserName, string Password);

    public sealed record E2eCustomer(string Name, [property: WartSensitive] string TaxCode);
}
