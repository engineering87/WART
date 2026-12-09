// (c) 2024 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE for details)
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WART_Core.Middleware;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

#pragma warning disable CS0618 // The obsolete no-auth overloads are still supported and tested on purpose

namespace WART_Tests.Middleware
{
    public class WartServiceCollectionExtensionTests
    {
        [Fact]
        public void AddWartMiddleware_InvalidHubType_Throws_Instead_Of_Falling_Back_To_NoAuth()
        {
            var services = new ServiceCollection();

            Assert.Throws<ArgumentOutOfRangeException>(
                () => services.AddWartMiddleware((WART_Core.Enum.HubType)99, "0123456789abcdef0123456789abcdef"));
        }

        [Fact]
        public void UseWartMiddleware_InvalidHubType_Throws_Instead_Of_Falling_Back_To_NoAuth()
        {
            var app = new ApplicationBuilder(new ServiceCollection().BuildServiceProvider());

            Assert.Throws<ArgumentOutOfRangeException>(
                () => app.UseWartMiddleware((WART_Core.Enum.HubType)99));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => app.UseWartMiddleware("hub", (WART_Core.Enum.HubType)99));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => app.UseWartMiddleware(new[] { "hub" }, (WART_Core.Enum.HubType)99));
        }

        [Fact]
        public void AddWartMiddleware_ShouldConfigureForwardedHeadersOptions()
        {
            // Arrange
            var services = new ServiceCollection();

            // Act
            services.AddWartMiddleware();

            // Assert
            var serviceProvider = services.BuildServiceProvider();
            var options = serviceProvider.GetService<IOptions<ForwardedHeadersOptions>>();
            Assert.NotNull(options);
            Assert.Equal(ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto, options.Value.ForwardedHeaders);
        }

        [Fact]
        public void AddWartMiddleware_ShouldAddConsoleLogging()
        {
            // Arrange
            var services = new ServiceCollection();

            // Act
            services.AddWartMiddleware();

            // Assert
            var serviceProvider = services.BuildServiceProvider();
            var loggerFactory = serviceProvider.GetService<ILoggerFactory>();
            var logger = loggerFactory?.CreateLogger("TestLogger");
            Assert.NotNull(logger);
        }

        [Theory]
        [InlineData("Development", true)]
        [InlineData("Production", false)]
        [InlineData(null, false)]
        public void AddWartMiddleware_DetailedErrors_Only_In_Development(string? environmentName, bool expected)
        {
            // Arrange
            var services = new ServiceCollection();
            if (environmentName is not null)
            {
                var env = new Moq.Mock<Microsoft.Extensions.Hosting.IHostEnvironment>();
                env.Setup(e => e.EnvironmentName).Returns(environmentName);
                services.AddSingleton(env.Object);
            }

            // Act
            services.AddWartMiddleware();

            // Assert
            var serviceProvider = services.BuildServiceProvider();
            var options = serviceProvider.GetService<IOptions<HubOptions>>();
            Assert.NotNull(options);
            Assert.Equal(expected, options.Value.EnableDetailedErrors);
            Assert.Equal(TimeSpan.FromSeconds(30), options.Value.ClientTimeoutInterval);
        }
    }
}
