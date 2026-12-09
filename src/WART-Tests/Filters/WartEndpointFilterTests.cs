// (c) 2026 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE.txt for details)
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;
using System.Text.Json;
using WART_Core.Filters;
using WART_Core.Services;

namespace WART_Tests.Filters
{
    public class WartEndpointFilterTests
    {
        public sealed class DummyService
        {
            public DummyService Self => this;
            public IntPtr Handle => IntPtr.Zero;
        }

        public sealed class Payload
        {
            public string Name { get; set; } = string.Empty;
        }

        // Signature mirrors a typical Minimal API handler.
        public static object Handler(int id, Payload body, CancellationToken ct, DummyService svc, HttpContext ctx) => new { ok = true };

        [Fact]
        public async Task Uses_Parameter_Names_And_Skips_Services_And_Infrastructure()
        {
            var services = new ServiceCollection();
            var queue = new WartEventQueueService();
            services.AddSingleton(queue);
            services.AddSingleton<DummyService>();
            var sp = services.BuildServiceProvider();

            var http = new DefaultHttpContext { RequestServices = sp };
            http.Request.Method = "POST";
            http.Request.Path = "/items/5";

            var method = typeof(WartEndpointFilterTests).GetMethod(nameof(Handler), BindingFlags.Public | BindingFlags.Static)!;
            http.SetEndpoint(new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(method), "test"));

            var context = EndpointFilterInvocationContext.Create(
                http, 5, new Payload { Name = "foo" }, CancellationToken.None, sp.GetRequiredService<DummyService>(), (HttpContext)http);

            var filter = new WartEndpointFilter();
            await filter.InvokeAsync(context, _ => ValueTask.FromResult<object?>(new { ok = true }));

            Assert.True(queue.TryDequeue(out var item));
            using var doc = JsonDocument.Parse(item.WartEvent.JsonRequestPayload);
            var root = doc.RootElement;

            Assert.Equal(5, root.GetProperty("id").GetInt32());
            Assert.Equal("foo", root.GetProperty("body").GetProperty("Name").GetString());
            Assert.False(root.TryGetProperty("ct", out _));
            Assert.False(root.TryGetProperty("svc", out _));
            Assert.False(root.TryGetProperty("ctx", out _));
        }

        [Fact]
        public async Task Excluded_Endpoint_Is_Not_Enqueued()
        {
            var services = new ServiceCollection();
            var queue = new WartEventQueueService();
            services.AddSingleton(queue);
            var http = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
            http.SetEndpoint(new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(new ExcludeWartAttribute()), "test"));

            var context = EndpointFilterInvocationContext.Create(http, 1);
            await new WartEndpointFilter().InvokeAsync(context, _ => ValueTask.FromResult<object?>(null));

            Assert.True(queue.IsEmpty);
        }
    }
}
