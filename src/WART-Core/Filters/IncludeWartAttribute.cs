// (c) 2026 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE for details)
using Microsoft.AspNetCore.Mvc.Filters;
using System;
using WART_Core.Configuration;

namespace WART_Core.Filters
{
    /// <summary>
    /// Marks a controller or action that generates WART events when
    /// <see cref="WartOptions.EndpointSelection"/> is <see cref="WartEndpointSelection.OptIn"/>.
    /// With the default selection (<see cref="WartEndpointSelection.All"/>) it has no effect.
    /// <see cref="ExcludeWartAttribute"/> wins when both are present.
    /// For Minimal APIs use <c>IncludeInWart()</c>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public sealed class IncludeWartAttribute : Attribute, IFilterMetadata
    {
    }
}
