// (c) 2026 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE.txt for details)
using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipelines;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;

namespace WART_Core.Helpers
{
    /// <summary>
    /// Prepares request arguments (controller action arguments or Minimal API handler arguments)
    /// for serialization into a <see cref="Entity.WartEvent"/>.
    /// Infrastructure values (e.g. <see cref="CancellationToken"/>, <see cref="HttpContext"/>, streams)
    /// are removed, and each remaining value is serialized independently so that a single
    /// non-serializable argument does not wipe out the whole request payload.
    /// </summary>
    public static class RequestArgumentsHelper
    {
        private static readonly Type[] InfrastructureTypes =
        [
            typeof(CancellationToken),
            typeof(HttpContext),
            typeof(HttpRequest),
            typeof(HttpResponse),
            typeof(ClaimsPrincipal),
            typeof(Stream),
            typeof(PipeReader),
            typeof(PipeWriter),
            typeof(IFormFile),
            typeof(IFormFileCollection),
            typeof(IServiceProvider)
        ];

        /// <summary>
        /// Returns <c>true</c> when the given type is an ASP.NET Core infrastructure type
        /// that must never be serialized into an event payload.
        /// </summary>
        public static bool IsInfrastructureType(Type type)
        {
            if (type is null)
                return false;

            foreach (var infra in InfrastructureTypes)
            {
                if (infra.IsAssignableFrom(type))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Builds a serializable snapshot of the request arguments.
        /// </summary>
        /// <param name="arguments">The raw arguments (name → value).</param>
        /// <param name="shouldSkip">Optional predicate to exclude additional arguments (e.g. injected services).</param>
        /// <returns>A dictionary whose values are already-serialized <see cref="JsonNode"/> instances.</returns>
        public static Dictionary<string, JsonNode> BuildSnapshot(
            IEnumerable<KeyValuePair<string, object>> arguments,
            Func<string, object, bool> shouldSkip = null)
        {
            var result = new Dictionary<string, JsonNode>();
            if (arguments is null)
                return result;

            foreach (var (name, value) in arguments)
            {
                if (value is not null && IsInfrastructureType(value.GetType()))
                    continue;

                if (shouldSkip?.Invoke(name, value) == true)
                    continue;

                try
                {
                    result[name] = value is null
                        ? null
                        : JsonSerializer.SerializeToNode(value, value.GetType(), SerializationHelper.Options);
                }
                catch (Exception)
                {
                    // A single non-serializable argument must not invalidate the whole payload.
                }
            }

            return result;
        }
    }
}
