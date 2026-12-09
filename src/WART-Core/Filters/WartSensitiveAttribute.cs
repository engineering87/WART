// (c) 2026 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE for details)
using System;
using WART_Core.Configuration;

namespace WART_Core.Filters
{
    /// <summary>
    /// Marks a property or field whose value must never appear in WART events.
    /// The value is replaced with <see cref="WartOptions.RedactedValue"/> in request and response payloads,
    /// whatever the property name and even when <see cref="WartOptions.RedactSensitiveData"/> is <c>false</c>.
    /// </summary>
    /// <example>
    /// <code>
    /// public record Customer(string Name, [property: WartSensitive] string TaxCode);
    /// </code>
    /// </example>
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false, Inherited = true)]
    public sealed class WartSensitiveAttribute : Attribute
    {
    }
}
