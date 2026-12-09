// (c) 2024 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE for details)
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Json.Nodes;
using WART_Core.Entity;
using WART_Core.Filters;
using WART_Core.Helpers;
using WART_Core.Services;

namespace WART_Core.Controllers
{
    public abstract class WartBaseController<THub> : Controller where THub : Hub
    {
        private readonly ILogger _logger;
        private readonly IHubContext<THub> _hubContext;

        // Strongly-typed, collision-free key for HttpContext.Items
        private sealed class RequestSnapshotKey { }
        private static readonly object ItemsRequestKey = new RequestSnapshotKey();

        protected WartBaseController(IHubContext<THub> hubContext, ILogger logger)
        {
            _hubContext = hubContext;
            _logger = logger;
        }

        /// <summary>
        /// Stores a snapshot of action arguments in <see cref="Microsoft.AspNetCore.Http.HttpContext.Items"/>
        /// under a collision-free typed key.
        /// </summary>
        public override void OnActionExecuting(ActionExecutingContext context)
        {
            if (context is not null && WartEndpointSelector.ShouldCapture(context.Filters, context.HttpContext?.RequestServices))
            {
                // Parameters bound from DI ([FromServices]) or special sources (CancellationToken, IFormFile, ...)
                // are not part of the request payload and are frequently not serializable.
                var skipped = new HashSet<string>(
                    (context.ActionDescriptor?.Parameters ?? [])
                        .Where(p => IsNonPayloadBindingSource(p.BindingInfo?.BindingSource))
                        .Select(p => p.Name),
                    StringComparer.Ordinal);

                var snapshot = new ReadOnlyDictionary<string, JsonNode>(
                    RequestArgumentsHelper.BuildSnapshot(
                        context.ActionArguments,
                        (name, _) => skipped.Contains(name)));

                context.HttpContext.Items[ItemsRequestKey] = snapshot;
            }

            base.OnActionExecuting(context);
        }

        /// <summary>
        /// Processes the executed action and sends the event to the SignalR hub if applicable.
        /// </summary>
        /// <param name="context">The action executed context.</param>
        public override void OnActionExecuted(ActionExecutedContext context)
        {
            if (context?.Result is ObjectResult objectResult)
            {
                // The snapshot exists only for endpoints that generate events (see OnActionExecuting).
                if (WartEndpointSelector.ShouldCapture(context.Filters, context.HttpContext?.RequestServices)
                    && context.HttpContext.Items.TryGetValue(ItemsRequestKey, out var snapshotObj))
                {
                    var http = context.HttpContext;

                    var wartEvent = new WartEvent(
                        request: snapshotObj,
                        response: objectResult.Value,
                        httpMethod: http?.Request.Method,
                        httpPath: http?.Request.Path,
                        remoteAddress: http?.Connection.RemoteIpAddress?.ToString()
                    )
                    {
                        // OkObjectResult, CreatedResult, ... carry the status code; a plain ObjectResult means 200.
                        HttpStatusCode = objectResult.StatusCode ?? http?.Response.StatusCode ?? 200
                    };

                    // Remove sensitive values before the event leaves the request.
                    PayloadRedactor.Apply(wartEvent, http?.RequestServices);

                    var queue = context.HttpContext?.RequestServices.GetService<WartEventQueueService>();
                    queue?.Enqueue(new WartEventWithFilters(wartEvent, [.. context.Filters]));
                }
            }

            base.OnActionExecuted(context);
        }

        private static bool IsNonPayloadBindingSource(BindingSource source)
            => source is not null &&
               (source == BindingSource.Services ||
                source == BindingSource.Special ||
                source == BindingSource.FormFile);
    }
}