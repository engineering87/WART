// (c) 2025 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE for details)
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Moq;
using WART_Core.Entity;
using WART_Core.Filters;
using WART_Core.Services;

namespace WART_Tests.Services
{
    public class WartEventWorkerTests
    {
        public class TestHub : Hub { }

        /// <summary>
        /// Exposes ExecuteAsync for testing.
        /// </summary>
        private class TestableWorker : WartEventWorker<TestHub>
        {
            public TestableWorker(WartEventQueueService queue, IHubContext<TestHub> hub, ILogger<WartEventWorker<TestHub>> logger)
                : base(queue, hub, logger) { }

            public Task RunAsync(CancellationToken ct) => ExecuteAsync(ct);
        }

        private static WartEventWithFilters MakeEvent(List<IFilterMetadata>? filters = null)
        {
            var evt = new WartEvent("GET", "/api/test", "127.0.0.1");
            return new WartEventWithFilters(evt, filters ?? []);
        }

        private static (TestableWorker worker, WartEventQueueService queue, Mock<IHubContext<TestHub>> hubMock) CreateWorker()
        {
            var queue = new WartEventQueueService();
            var hubMock = new Mock<IHubContext<TestHub>>();
            var clientsMock = new Mock<IHubClients>();
            var clientProxyMock = new Mock<IClientProxy>();

            clientsMock.Setup(c => c.All).Returns(clientProxyMock.Object);
            clientsMock.Setup(c => c.Group(It.IsAny<string>())).Returns(clientProxyMock.Object);
            hubMock.Setup(h => h.Clients).Returns(clientsMock.Object);

            var logger = new Mock<ILogger<WartEventWorker<TestHub>>>();
            var worker = new TestableWorker(queue, hubMock.Object, logger.Object);

            return (worker, queue, hubMock);
        }

        [Fact]
        public async Task Stops_Gracefully_When_Cancelled()
        {
            var (worker, queue, _) = CreateWorker();

            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));

            // TaskCanceledException is expected — BackgroundService base class
            // normally swallows it on shutdown.
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => worker.RunAsync(cts.Token));
        }

        [Fact]
        public async Task Waits_Without_Dequeuing_When_No_Clients_Are_Connected()
        {
            var (worker, queue, hubMock) = CreateWorker();
            var item = MakeEvent();
            queue.Enqueue(item);

            // With no connected clients the worker delays without dequeuing.
            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(600));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => worker.RunAsync(cts.Token));

            // Event remains in the queue because HasConnectedClientsFor<TestHub> is false.
            Assert.Equal(1, queue.Count);
        }

        public class ConnectedHub : WART_Core.Hubs.WartHubBase
        {
            public ConnectedHub() : base(null!) { }
        }

        private sealed class ConnectedHubWorker : WartEventWorker<ConnectedHub>
        {
            public ConnectedHubWorker(WartEventQueueService queue, IHubContext<ConnectedHub> hub)
                : base(queue, hub, new Mock<ILogger<WartEventWorker<ConnectedHub>>>().Object) { }

            public Task RunAsync(CancellationToken ct) => ExecuteAsync(ct);
        }

        [Fact]
        public async Task Stops_When_Queue_Is_Completed_Instead_Of_Spinning()
        {
            // Simulate one connected client on ConnectedHub so the worker waits on the queue.
            var callerContext = new Mock<HubCallerContext>();
            callerContext.Setup(c => c.ConnectionId).Returns("conn-" + Guid.NewGuid());
            callerContext.Setup(c => c.Features).Returns(new Microsoft.AspNetCore.Http.Features.FeatureCollection());
            var hub = new ConnectedHub { Context = callerContext.Object, Groups = new Mock<IGroupManager>().Object };
            await hub.OnConnectedAsync();

            try
            {
                var queue = new WartEventQueueService();
                queue.Complete();
                var worker = new ConnectedHubWorker(queue, new Mock<IHubContext<ConnectedHub>>().Object);

                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                await worker.RunAsync(cts.Token);

                Assert.False(cts.IsCancellationRequested);
            }
            finally
            {
                await hub.OnDisconnectedAsync(null!);
            }
        }

        /// <summary>
        /// Registers a fake connected client on <see cref="ConnectedHub"/> so the worker processes the queue.
        /// </summary>
        private static async Task<ConnectedHub> ConnectFakeClientAsync()
        {
            var callerContext = new Mock<HubCallerContext>();
            callerContext.Setup(c => c.ConnectionId).Returns("conn-" + Guid.NewGuid());
            callerContext.Setup(c => c.Features).Returns(new Microsoft.AspNetCore.Http.Features.FeatureCollection());
            var hub = new ConnectedHub { Context = callerContext.Object, Groups = new Mock<IGroupManager>().Object };
            await hub.OnConnectedAsync();
            return hub;
        }

        private static (Mock<IHubContext<ConnectedHub>> hub, Mock<IClientProxy> all, Mock<IClientProxy> group) MockHubContext()
        {
            var all = new Mock<IClientProxy>();
            var group = new Mock<IClientProxy>();
            var clients = new Mock<IHubClients>();
            clients.Setup(c => c.All).Returns(all.Object);
            clients.Setup(c => c.Group(It.IsAny<string>())).Returns(group.Object);
            var hub = new Mock<IHubContext<ConnectedHub>>();
            hub.Setup(h => h.Clients).Returns(clients.Object);
            return (hub, all, group);
        }

        private static async Task WaitUntilAsync(Func<bool> condition)
        {
            var deadline = DateTime.UtcNow.AddSeconds(20);
            while (!condition())
            {
                if (DateTime.UtcNow > deadline)
                    throw new TimeoutException("Condition not met.");
                await Task.Delay(20);
            }
        }

        [Fact]
        public async Task Failed_Send_Is_Retried_And_Then_Delivered()
        {
            var client = await ConnectFakeClientAsync();
            try
            {
                var (hub, all, _) = MockHubContext();
                var attempts = 0;
                all.Setup(p => p.SendCoreAsync("Send", It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
                    .Returns(() => ++attempts == 1
                        ? Task.FromException(new InvalidOperationException("transient"))
                        : Task.CompletedTask);

                var queue = new WartEventQueueService();
                queue.Enqueue(MakeEvent());
                var worker = new ConnectedHubWorker(queue, hub.Object);

                using var cts = new CancellationTokenSource();
                var run = worker.RunAsync(cts.Token);
                await WaitUntilAsync(() => attempts >= 2);
                cts.Cancel();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);

                Assert.Equal(2, attempts);
                Assert.Equal(0, queue.Count);
            }
            finally
            {
                await client.OnDisconnectedAsync(null!);
            }
        }

        [Fact]
        public async Task Event_In_Flight_Is_Requeued_On_Shutdown()
        {
            var client = await ConnectFakeClientAsync();
            try
            {
                var (hub, all, _) = MockHubContext();
                var sending = new TaskCompletionSource();
                all.Setup(p => p.SendCoreAsync("Send", It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
                    .Returns((string _, object?[] _, CancellationToken ct) =>
                    {
                        sending.TrySetResult();
                        return Task.Delay(Timeout.Infinite, ct);
                    });

                var queue = new WartEventQueueService();
                queue.Enqueue(MakeEvent());
                var worker = new ConnectedHubWorker(queue, hub.Object);

                using var cts = new CancellationTokenSource();
                var run = worker.RunAsync(cts.Token);
                await sending.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
                cts.Cancel();
                await run.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken).ContinueWith(_ => { }, TestContext.Current.CancellationToken);

                // The event was not lost: it is back in the queue for the next start.
                Assert.Equal(1, queue.Count);
            }
            finally
            {
                await client.OnDisconnectedAsync(null!);
            }
        }

        [Fact]
        public async Task Group_Events_Are_Sent_Only_To_The_Groups()
        {
            var client = await ConnectFakeClientAsync();
            try
            {
                var (hub, all, group) = MockHubContext();
                var sent = 0;
                group.Setup(p => p.SendCoreAsync("Send", It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
                    .Returns(() => { Interlocked.Increment(ref sent); return Task.CompletedTask; });

                var queue = new WartEventQueueService();
                queue.Enqueue(MakeEvent([new GroupWartAttribute("a", "b", "a")]));
                queue.Enqueue(MakeEvent([new ExcludeWartAttribute()]));
                var worker = new ConnectedHubWorker(queue, hub.Object);

                using var cts = new CancellationTokenSource();
                var run = worker.RunAsync(cts.Token);
                await WaitUntilAsync(() => queue.Count == 0 && Volatile.Read(ref sent) == 2);
                cts.Cancel();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);

                hub.Verify(h => h.Clients.Group("a"), Times.Once);
                hub.Verify(h => h.Clients.Group("b"), Times.Once);
                all.Verify(p => p.SendCoreAsync(It.IsAny<string>(), It.IsAny<object?[]>(), It.IsAny<CancellationToken>()), Times.Never);
            }
            finally
            {
                await client.OnDisconnectedAsync(null!);
            }
        }

        [Fact]
        public async Task Event_Is_Dropped_After_Max_Retries()
        {
            var client = await ConnectFakeClientAsync();
            try
            {
                var (hub, all, _) = MockHubContext();
                var attempts = 0;
                all.Setup(p => p.SendCoreAsync("Send", It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
                    .Returns(() =>
                    {
                        Interlocked.Increment(ref attempts);
                        return Task.FromException(new InvalidOperationException("always failing"));
                    });

                var queue = new WartEventQueueService();
                queue.Enqueue(MakeEvent());
                var worker = new ConnectedHubWorker(queue, hub.Object);

                using var cts = new CancellationTokenSource();
                var run = worker.RunAsync(cts.Token);

                // First attempt + 5 retries with exponential backoff (200 + 400 + 800 + 1600 + 3200 ms).
                await WaitUntilAsync(() => Volatile.Read(ref attempts) == 6 && queue.Count == 0);
                await Task.Delay(500, TestContext.Current.CancellationToken);
                cts.Cancel();
                await run.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)
                    .ContinueWith(_ => { }, TestContext.Current.CancellationToken);

                // The event is not sent again nor left in the queue.
                Assert.Equal(6, Volatile.Read(ref attempts));
                Assert.Equal(0, queue.Count);
            }
            finally
            {
                await client.OnDisconnectedAsync(null!);
            }
        }
    }
}
