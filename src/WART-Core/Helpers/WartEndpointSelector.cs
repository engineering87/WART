// (c) 2026 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE for details)
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Linq;
using WART_Core.Configuration;
using WART_Core.Filters;

namespace WART_Core.Helpers
{
    /// <summary>
    /// Decides whether an endpoint generates WART events, from its filters or metadata
    /// and <see cref="WartOptions.EndpointSelection"/>.
    /// </summary>
    internal static class WartEndpointSelector
    {
        /// <param name="markers">The action filters (Controllers) or the endpoint metadata (Minimal APIs).</param>
        /// <param name="services">The request services, used to read <see cref="WartOptions"/>.</param>
        public static bool ShouldCapture(IEnumerable<object> markers, IServiceProvider services)
        {
            var list = markers as IReadOnlyCollection<object> ?? markers?.ToList() ?? [];

            if (list.OfType<ExcludeWartAttribute>().Any())
                return false;

            var selection = services?.GetService<IOptions<WartOptions>>()?.Value.EndpointSelection
                ?? WartEndpointSelection.All;

            return selection != WartEndpointSelection.OptIn || list.OfType<IncludeWartAttribute>().Any();
        }
    }
}
