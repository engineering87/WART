// (c) 2026 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE.txt for details)
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WART_Core.Authentication.JWT;
using WART_Core.Hubs;

namespace WART_Tests.Authentication
{
    public class JwtServiceCollectionExtensionTests
    {
        private const string ValidKey = "0123456789abcdef0123456789abcdef";

        private static JwtBearerOptions GetOptions(string key = ValidKey)
        {
            var services = new ServiceCollection();
            services.AddJwtMiddleware(key);
            var sp = services.BuildServiceProvider();
            return sp.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);
        }

        private static MessageReceivedContext CreateContext(string path, bool isHub, string? token)
        {
            var http = new DefaultHttpContext();
            http.Request.Path = path;
            if (token is not null)
            {
                http.Request.QueryString = new QueryString("?access_token=" + token);
            }

            var metadata = isHub
                ? new EndpointMetadataCollection(new HubMetadata(typeof(WartHubJwt)))
                : new EndpointMetadataCollection();
            http.SetEndpoint(new Endpoint(_ => Task.CompletedTask, metadata, path));

            var scheme = new AuthenticationScheme(JwtBearerDefaults.AuthenticationScheme, null, typeof(JwtBearerHandler));
            return new MessageReceivedContext(http, scheme, new JwtBearerOptions());
        }

        [Theory]
        [InlineData("short")]
        [InlineData("0123456789abcdef0123456789abcde")] // 31 bytes
        public void Rejects_Keys_Shorter_Than_256_Bits(string key)
        {
            var services = new ServiceCollection();

            Assert.Throws<ArgumentException>(() => services.AddJwtMiddleware(key));
        }

        [Fact]
        public void Accepts_256_Bit_Key()
        {
            var options = GetOptions();

            Assert.NotNull(options.TokenValidationParameters.IssuerSigningKey);
        }

        [Fact]
        public void Uses_Builtin_Lifetime_Validation_And_Hides_Error_Details()
        {
            var options = GetOptions();
            var tvp = options.TokenValidationParameters;

            // A custom LifetimeValidator would bypass the "nbf" (not before) check.
            Assert.Null(tvp.LifetimeValidator);
            Assert.True(tvp.ValidateLifetime);
            Assert.True(tvp.RequireExpirationTime);
            Assert.Equal(TimeSpan.Zero, tvp.ClockSkew);
            Assert.False(options.IncludeErrorDetails);
        }

        [Fact]
        public async Task Query_Token_Is_Accepted_For_Hub_Requests()
        {
            var context = CreateContext("/warthub/negotiate", isHub: true, token: "abc");

            await JwtServiceCollectionExtension.ReadHubAccessTokenFromQuery(context);

            Assert.Equal("abc", context.Token);
        }

        [Fact]
        public async Task Query_Token_Is_Ignored_For_Api_Requests()
        {
            var context = CreateContext("/api/test", isHub: false, token: "abc");

            await JwtServiceCollectionExtension.ReadHubAccessTokenFromQuery(context);

            Assert.Null(context.Token);
        }

        [Fact]
        public async Task Query_Token_Is_Accepted_For_Registered_Hub_Path_Before_Routing()
        {
            var services = new ServiceCollection();
            var registry = new WART_Core.Middleware.WartHubPathRegistry();
            registry.Add("/warthub");
            services.AddSingleton(registry);

            var http = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
            http.Request.Path = "/warthub/negotiate";
            http.Request.QueryString = new QueryString("?access_token=abc");
            var scheme = new AuthenticationScheme(JwtBearerDefaults.AuthenticationScheme, null, typeof(JwtBearerHandler));
            var context = new MessageReceivedContext(http, scheme, new JwtBearerOptions());

            await JwtServiceCollectionExtension.ReadHubAccessTokenFromQuery(context);
            Assert.Equal("abc", context.Token);

            // A non-hub path with a similar prefix must not match.
            http.Request.Path = "/warthubX/api";
            context.Token = null;
            await JwtServiceCollectionExtension.ReadHubAccessTokenFromQuery(context);
            Assert.Null(context.Token);
        }

        [Fact]
        public async Task Configured_Event_Uses_Hub_Only_Query_Token()
        {
            var options = GetOptions();
            var context = CreateContext("/api/test", isHub: false, token: "abc");

            await options.Events.OnMessageReceived(context);

            Assert.Null(context.Token);
        }
    }
}
