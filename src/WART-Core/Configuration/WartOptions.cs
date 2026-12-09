// (c) 2026 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE for details)
using System;
using System.Collections.Generic;

namespace WART_Core.Configuration
{
    /// <summary>
    /// Options of WART. Configure them with
    /// <c>builder.Services.Configure&lt;WartOptions&gt;(options =&gt; { ... })</c>.
    /// </summary>
    public sealed class WartOptions
    {
        /// <summary>
        /// The keywords used by default to recognize sensitive properties.
        /// </summary>
        public static IReadOnlyList<string> DefaultSensitiveKeywords { get; } =
        [
            "password",
            "passwd",
            "secret",
            "token",
            "apikey",
            "authorization",
            "cookie",
            "credential",
            "privatekey",
            "connectionstring",
            "creditcard",
            "cardnumber",
            "cvv",
            "iban"
        ];

        /// <summary>
        /// When <c>true</c> (the default), the values of sensitive properties in the request and response
        /// payloads are replaced with <see cref="RedactedValue"/> before the event is queued.
        /// </summary>
        public bool RedactSensitiveData { get; set; } = true;

        /// <summary>
        /// Keywords that identify sensitive properties. A property, argument or dictionary key is sensitive
        /// when its name contains one of the keywords. The comparison ignores case, <c>_</c>, <c>-</c> and
        /// <c>.</c>, so the keyword <c>token</c> matches <c>token</c>, <c>accessToken</c>,
        /// <c>refresh_token</c> and <c>X-Api-Token</c>.
        /// Contains <see cref="DefaultSensitiveKeywords"/> by default: add or remove keywords as needed.
        /// </summary>
        public ISet<string> SensitiveKeywords { get; } =
            new HashSet<string>(DefaultSensitiveKeywords, StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// The value written in place of a sensitive value.
        /// </summary>
        public const string RedactedValue = "***";
    }
}
