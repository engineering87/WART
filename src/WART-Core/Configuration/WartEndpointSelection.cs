// (c) 2026 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE for details)
namespace WART_Core.Configuration
{
    /// <summary>
    /// Defines which endpoints generate WART events.
    /// </summary>
    public enum WartEndpointSelection
    {
        /// <summary>
        /// Every WART endpoint generates events, except those marked with
        /// <see cref="Filters.ExcludeWartAttribute"/> / <c>ExcludeFromWart()</c>. This is the default.
        /// </summary>
        All = 0,

        /// <summary>
        /// Only endpoints marked with <see cref="Filters.IncludeWartAttribute"/> / <c>IncludeInWart()</c>
        /// generate events. <see cref="Filters.ExcludeWartAttribute"/> still wins when both are present.
        /// </summary>
        OptIn = 1
    }
}
