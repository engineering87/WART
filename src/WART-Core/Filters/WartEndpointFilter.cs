// (c) 2024-2026 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE for details)
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using WART_Core.Entity;
using WART_Core.Helpers;
using WART_Core.Services;

namespace WART_Core.Filters
{
    /// <summary>
    /// An <see cref="IEndpointFilter"/> that captures Minimal API request/response data
    /// and enqueues a <see cref="WartEvent"/> for SignalR broadcast.
    /// Respects <see cref="ExcludeWartAttribute"/> and <see cref="GroupWartAttribute"/> 
    /// when applied as endpoint metadata.
    /// </summary>
    public sealed class WartEndpointFilter : IEndpointFilter
    {
        public async ValueTask<object> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
        {
            var endpoint = context.HttpContext.GetEndpoint();
            var metadata = endpoint?.Metadata;

            // Skip endpoints excluded with ExcludeFromWart(), or not included in opt-in mode.
            if (!WartEndpointSelector.ShouldCapture(metadata ?? (IEnumerable<object>)[], context.HttpContext.RequestServices))
            {
                return await next(context);
            }

            // Capture request arguments, using the handler's parameter names when available
            // and skipping injected services / infrastructure values.
            var requestArgs = CaptureArguments(context, metadata);

            // Invoke the next filter/handler.
            var result = await next(context);

            // Build the WartEvent from request/response data.
            var httpContext = context.HttpContext;
            var wartEvent = new WartEvent(
                request: requestArgs,
                response: result,
                httpMethod: httpContext.Request.Method,
                httpPath: httpContext.Request.Path,
                remoteAddress: httpContext.Connection.RemoteIpAddress?.ToString()
            )
            {
                // IResult values (Results.Ok, Results.Created, ...) carry the status code.
                HttpStatusCode = result is IStatusCodeHttpResult { StatusCode: int statusCode }
                    ? statusCode
                    : httpContext.Response.StatusCode
            };

            // Remove sensitive values before the event leaves the request.
            PayloadRedactor.Apply(wartEvent, httpContext.RequestServices);

            // Collect IFilterMetadata from endpoint metadata for group routing support.
            var filters = metadata?
                .OfType<IFilterMetadata>()
                .ToList() ?? [];

            var queue = httpContext.RequestServices.GetService(typeof(WartEventQueueService)) as WartEventQueueService;
            if (queue is not null)
            {
                queue.Enqueue(new WartEventWithFilters(wartEvent, filters));
            }
            else
            {
                // WartEventQueueService not registered — event will be lost.
                System.Diagnostics.Debug.WriteLine("WartEventQueueService is not registered. Event was not enqueued.");
            }

            return result;
        }

        private static Dictionary<string, JsonNode> CaptureArguments(
            EndpointFilterInvocationContext context,
            EndpointMetadataCollection metadata)
        {
            var parameters = metadata?.GetMetadata<MethodInfo>()?.GetParameters();
            var useParameterInfo = parameters is not null && parameters.Length == context.Arguments.Count;
            var isService = context.HttpContext.RequestServices?.GetService(typeof(IServiceProviderIsService)) as IServiceProviderIsService;

            var raw = new List<KeyValuePair<string, object>>(context.Arguments.Count);
            var skipped = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < context.Arguments.Count; i++)
            {
                var parameter = useParameterInfo ? parameters[i] : null;
                var name = string.IsNullOrEmpty(parameter?.Name) ? $"arg{i}" : parameter.Name;

                if (parameter is not null && IsServiceParameter(parameter, isService))
                {
                    skipped.Add(name);
                }

                raw.Add(new KeyValuePair<string, object>(name, context.Arguments[i]));
            }

            return RequestArgumentsHelper.BuildSnapshot(raw, (name, _) => skipped.Contains(name));
        }

        private static bool IsServiceParameter(ParameterInfo parameter, IServiceProviderIsService isService)
        {
            if (parameter.GetCustomAttributes(inherit: true).OfType<IFromServiceMetadata>().Any())
                return true;

            if (RequestArgumentsHelper.IsInfrastructureType(parameter.ParameterType))
                return true;

            return isService?.IsService(parameter.ParameterType) == true;
        }
    }
}
