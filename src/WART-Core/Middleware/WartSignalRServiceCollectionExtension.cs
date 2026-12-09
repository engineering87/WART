// (c) 2026 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE.txt for details)
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;

namespace WART_Core.Middleware
{
    /// <summary>
    /// Shared SignalR configuration used by every WART hub type.
    /// </summary>
    internal static class WartSignalRServiceCollectionExtension
    {
        /// <summary>
        /// Registers SignalR with WART's timeouts. Detailed hub errors (exception messages sent
        /// to clients) are enabled only when the host runs in the Development environment.
        /// </summary>
        internal static IServiceCollection AddWartSignalR(this IServiceCollection services)
        {
            services.AddSignalR(options =>
            {
                options.HandshakeTimeout = TimeSpan.FromSeconds(15);
                options.KeepAliveInterval = TimeSpan.FromSeconds(15);
                options.ClientTimeoutInterval = TimeSpan.FromSeconds(30);
            });

            services.AddOptions<HubOptions>()
                .Configure<IServiceProvider>((options, serviceProvider) =>
                {
                    var environment = serviceProvider.GetService<IHostEnvironment>();
                    options.EnableDetailedErrors = environment?.IsDevelopment() == true;
                });

            return services;
        }
    }
}
