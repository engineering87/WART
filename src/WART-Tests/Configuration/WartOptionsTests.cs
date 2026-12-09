// (c) 2026 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE for details)
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WART_Core.Configuration;
using WART_Core.Enum;
using WART_Core.Middleware;
using WART_Core.Services;
using WART_Tests.EndToEnd;

namespace WART_Tests.Configuration
{
    public class WartOptionsTests
    {
        private const string Key = WartTestHost.TokenKey;

        [Fact]
        public void Defaults()
        {
            var options = new WartOptions();

            Assert.Equal(WartEventQueueService.DefaultCapacity, options.QueueCapacity);
            Assert.Equal(WartEndpointSelection.All, options.EndpointSelection);
            Assert.True(options.RedactSensitiveData);
        }

        [Theory]
        [InlineData(HubType.JwtAuthentication)]
        [InlineData(HubType.CookieAuthentication)]
        public void Queue_Uses_The_Configured_Capacity(HubType hubType)
        {
            var services = new ServiceCollection();
            services.AddWartMiddleware(hubType, Key);
            services.Configure<WartOptions>(o => o.QueueCapacity = 5);

            using var provider = services.BuildServiceProvider();

            Assert.Equal(5, provider.GetRequiredService<WartEventQueueService>().Capacity);
        }

        [Fact]
        public void Queue_Uses_The_Default_Capacity_When_Not_Configured()
        {
            var services = new ServiceCollection();
            services.AddWartMiddleware(HubType.JwtAuthentication, Key);

            using var provider = services.BuildServiceProvider();

            Assert.Equal(WartEventQueueService.DefaultCapacity, provider.GetRequiredService<WartEventQueueService>().Capacity);
        }

        [Fact]
        public void Full_Queue_Drops_The_Oldest_Events()
        {
            var services = new ServiceCollection();
            services.AddWartMiddleware(HubType.JwtAuthentication, Key);
            services.Configure<WartOptions>(o => o.QueueCapacity = 2);
            using var provider = services.BuildServiceProvider();
            var queue = provider.GetRequiredService<WartEventQueueService>();

            for (var i = 1; i <= 3; i++)
                queue.Enqueue(new(new WART_Core.Entity.WartEvent("GET", "/" + i, ""), []));

            Assert.Equal(2, queue.Count);
            Assert.True(queue.TryDequeue(out var oldestKept));
            Assert.Equal("/2", oldestKept.WartEvent.HttpPath);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void Invalid_Queue_Capacity_Is_Rejected(int capacity)
        {
            var services = new ServiceCollection();
            services.AddWartMiddleware(HubType.JwtAuthentication, Key);
            services.Configure<WartOptions>(o => o.QueueCapacity = capacity);
            using var provider = services.BuildServiceProvider();

            var ex = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<WartOptions>>().Value);
            Assert.Contains("QueueCapacity", ex.Message);
        }

        [Fact]
        public async Task Invalid_Options_Stop_The_Application_At_Startup()
        {
            var ex = await Assert.ThrowsAsync<OptionsValidationException>(() =>
                WartTestHost.StartAsync(HubType.JwtAuthentication,
                    configureServices: s => s.Configure<WartOptions>(o => o.EndpointSelection = (WartEndpointSelection)42)));

            Assert.Contains("EndpointSelection", ex.Message);
        }

        [Fact]
        public void Options_Can_Be_Bound_From_Configuration()
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Wart:QueueCapacity"] = "50000",
                    ["Wart:EndpointSelection"] = "OptIn",
                    ["Wart:SensitiveKeywords:0"] = "taxcode"
                })
                .Build();

            var services = new ServiceCollection();
            services.AddWartMiddleware(HubType.JwtAuthentication, Key);
            services.Configure<WartOptions>(configuration.GetSection("Wart"));
            using var provider = services.BuildServiceProvider();

            var options = provider.GetRequiredService<IOptions<WartOptions>>().Value;
            Assert.Equal(50_000, options.QueueCapacity);
            Assert.Equal(WartEndpointSelection.OptIn, options.EndpointSelection);
            // Keywords from configuration are added to the defaults.
            Assert.Contains("taxcode", options.SensitiveKeywords);
            Assert.Contains("password", options.SensitiveKeywords);
            Assert.Equal(50_000, provider.GetRequiredService<WartEventQueueService>().Capacity);
        }
    }
}
