// (c) 2026 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE for details)
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using WART_Core.Configuration;
using WART_Core.Services;

namespace WART_Core.Middleware
{
    /// <summary>
    /// Registers the services shared by every hub type.
    /// </summary>
    internal static class WartCoreServiceCollectionExtension
    {
        /// <summary>
        /// Registers <see cref="WartOptions"/> (validated at startup) and the event queue,
        /// sized with <see cref="WartOptions.QueueCapacity"/>.
        /// </summary>
        public static IServiceCollection AddWartCore(this IServiceCollection services)
        {
            services.AddOptions<WartOptions>()
                .Validate(o => o.QueueCapacity >= 1, "WartOptions.QueueCapacity must be at least 1.")
                .Validate(o => System.Enum.IsDefined(o.EndpointSelection), "WartOptions.EndpointSelection is not a defined value.")
                .ValidateOnStart();

            services.TryAddSingleton(sp =>
                new WartEventQueueService(sp.GetRequiredService<IOptions<WartOptions>>().Value.QueueCapacity));

            return services;
        }
    }
}
