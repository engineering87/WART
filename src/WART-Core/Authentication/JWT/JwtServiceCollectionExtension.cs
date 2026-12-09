// (c) 2021 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE.txt for details)
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using System;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using WART_Core.Hubs;
using WART_Core.Middleware;
using WART_Core.Services;

namespace WART_Core.Authentication.JWT
{
    public static class JwtServiceCollectionExtension
    {
        /// <summary>
        /// Minimum size of the symmetric signing key (256 bits, required by HMAC-SHA256).
        /// </summary>
        public const int MinimumKeySizeInBytes = 32;

        /// <summary>
        /// Name of the query-string parameter that carries the access token for SignalR connections
        /// (browsers cannot set the Authorization header on WebSocket / SSE requests).
        /// </summary>
        public const string AccessTokenQueryParameter = "access_token";

        /// <summary>
        /// Returns <c>true</c> when the request targets a SignalR hub endpoint.
        /// Only these requests may carry the access token in the query string.
        /// </summary>
        internal static bool IsHubRequest(HttpContext httpContext)
        {
            if (httpContext is null)
                return false;

            // Preferred: endpoint routing has already selected a SignalR hub endpoint.
            if (httpContext.GetEndpoint()?.Metadata.GetMetadata<HubMetadata>() is not null)
                return true;

            // Fallback when authentication runs before routing: match the mapped WART hub paths.
            var registry = httpContext.RequestServices?.GetService<WartHubPathRegistry>();
            return registry?.IsHubPath(httpContext.Request.Path) == true;
        }

        /// <summary>
        /// Reads the access token from the query string, but only for SignalR hub requests,
        /// so that regular API calls never accept tokens in URLs (which end up in logs and history).
        /// </summary>
        internal static Task ReadHubAccessTokenFromQuery(MessageReceivedContext context)
        {
            if (string.IsNullOrEmpty(context.Token) && IsHubRequest(context.HttpContext))
            {
                var accessToken = context.Request.Query[AccessTokenQueryParameter];
                if (!string.IsNullOrEmpty(accessToken))
                {
                    context.Token = accessToken;
                }
            }

            return Task.CompletedTask;
        }

        /// <summary>
        /// Adds JWT authentication middleware to the service collection.
        /// Configures the authentication parameters, SignalR settings, and response compression.
        /// </summary>
        /// <param name="services">The service collection to add the middleware to.</param>
        /// <param name="tokenKey">The secret key used to sign and validate the JWT tokens.</param>
        /// <param name="validIssuer">Optional. When provided, JWT issuer validation is enabled and tokens must match this value.</param>
        /// <param name="validAudience">Optional. When provided, JWT audience validation is enabled and tokens must match this value.</param>
        /// <returns>The updated service collection.</returns>
        /// <exception cref="ArgumentException">
        /// Thrown if the token key is null, empty or shorter than <see cref="MinimumKeySizeInBytes"/> bytes.
        /// </exception>
        public static IServiceCollection AddJwtMiddleware(this IServiceCollection services, string tokenKey,
            string validIssuer = null, string validAudience = null)
        {
            // Validate that the token key is provided
            if (string.IsNullOrEmpty(tokenKey))
            {
                throw new ArgumentException("Invalid token key");
            }

            // HMAC-SHA256 requires a key of at least 256 bits: fail fast at startup
            // instead of rejecting every token at runtime.
            if (Encoding.UTF8.GetByteCount(tokenKey) < MinimumKeySizeInBytes)
            {
                throw new ArgumentException(
                    $"The JWT token key must be at least {MinimumKeySizeInBytes} bytes ({MinimumKeySizeInBytes * 8} bits) long.",
                    nameof(tokenKey));
            }

            // Configure forwarded headers (to support proxy scenarios, e.g., when behind a load balancer)
            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders =
                    ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            });

            // Add logging for debugging purposes
            services.AddLogging(configure => configure.AddConsole());

            // Create a symmetric security key from the provided token key
            var key = Encoding.UTF8.GetBytes(tokenKey);
            var securityKey = new SymmetricSecurityKey(key);

            // Configure authentication using JWT Bearer token
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                // Do not disclose token validation failure details to clients.
                options.IncludeErrorDetails = false;
                options.TokenValidationParameters =
                    new TokenValidationParameters
                    {
                        // Built-in lifetime validation checks both "exp" and "nbf".
                        // Tokens without expiration are rejected and no clock skew is tolerated
                        // (same strictness as the previous custom validator).
                        RequireExpirationTime = true,
                        ClockSkew = TimeSpan.Zero,
                        ValidateAudience = !string.IsNullOrEmpty(validAudience),
                        ValidAudience = validAudience,
                        ValidateIssuer = !string.IsNullOrEmpty(validIssuer),
                        ValidIssuer = validIssuer,
                        ValidateActor = false,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = securityKey
                    };
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = ReadHubAccessTokenFromQuery
                };
            });

            // Register WART event queue as a singleton service.
            services.TryAddSingleton<WartEventQueueService>();

            // Registry of mapped hub paths (filled by UseWartMiddleware).
            services.TryAddSingleton<WartHubPathRegistry>();

            // Register the WART event worker as a hosted service.
            services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, WartEventWorker<WartHubJwt>>());

            // Configure SignalR options, including error handling and timeouts
            services.AddWartSignalR();

            // Configure response compression to support additional MIME types
            services.AddResponseCompression(opts =>
            {
                opts.EnableForHttps = true;
                opts.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(["application/octet-stream"]);
                opts.Providers.Add<BrotliCompressionProvider>();
                opts.Providers.Add<GzipCompressionProvider>();
            });
            services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
            services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);

            return services;
        }
    }
}
