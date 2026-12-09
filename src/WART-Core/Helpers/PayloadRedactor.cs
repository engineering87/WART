// (c) 2026 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE for details)
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using WART_Core.Configuration;
using WART_Core.Entity;

namespace WART_Core.Helpers
{
    /// <summary>
    /// Replaces the values of sensitive properties in event payloads, based on <see cref="WartOptions"/>.
    /// </summary>
    internal static class PayloadRedactor
    {
        private static readonly WartOptions DefaultOptions = new();

        /// <summary>
        /// Redacts the request and response payloads of <paramref name="wartEvent"/> using the
        /// <see cref="WartOptions"/> registered in <paramref name="services"/> (or the defaults).
        /// </summary>
        public static void Apply(WartEvent wartEvent, IServiceProvider services)
        {
            if (wartEvent is null)
                return;

            var options = services?.GetService<IOptions<WartOptions>>()?.Value ?? DefaultOptions;
            if (!options.RedactSensitiveData || options.SensitiveKeywords.Count == 0)
                return;

            var keywords = options.SensitiveKeywords
                .Select(Normalize)
                .Where(k => k.Length > 0)
                .ToArray();

            wartEvent.JsonRequestPayload = Redact(wartEvent.JsonRequestPayload, keywords);
            wartEvent.JsonResponsePayload = Redact(wartEvent.JsonResponsePayload, keywords);
        }

        /// <summary>
        /// Returns <paramref name="json"/> with the values of sensitive properties replaced.
        /// Values that are not JSON objects or arrays are returned unchanged.
        /// </summary>
        public static string Redact(string json, IReadOnlyCollection<string> normalizedKeywords)
        {
            if (string.IsNullOrWhiteSpace(json) || normalizedKeywords.Count == 0)
                return json;

            var first = json.TrimStart()[0];
            if (first != '{' && first != '[')
                return json;

            JsonNode root;
            try
            {
                root = JsonNode.Parse(json);
            }
            catch (JsonException)
            {
                return json;
            }

            return RedactNode(root, normalizedKeywords)
                ? root.ToJsonString(SerializationHelper.Options)
                : json;
        }

        /// <summary>
        /// Lower-cases <paramref name="name"/> and removes the separators <c>_</c>, <c>-</c> and <c>.</c>.
        /// </summary>
        public static string Normalize(string name)
        {
            if (string.IsNullOrEmpty(name))
                return string.Empty;

            var builder = new StringBuilder(name.Length);
            foreach (var c in name)
            {
                if (c is not ('_' or '-' or '.') && !char.IsWhiteSpace(c))
                    builder.Append(char.ToLowerInvariant(c));
            }
            return builder.ToString();
        }

        private static bool IsSensitive(string name, IReadOnlyCollection<string> normalizedKeywords)
        {
            var normalized = Normalize(name);
            foreach (var keyword in normalizedKeywords)
            {
                if (normalized.Contains(keyword, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        /// <returns><c>true</c> when at least one value was redacted.</returns>
        private static bool RedactNode(JsonNode node, IReadOnlyCollection<string> keywords)
        {
            var changed = false;

            switch (node)
            {
                case JsonObject obj:
                    foreach (var (name, value) in obj.ToList())
                    {
                        if (IsSensitive(name, keywords))
                        {
                            if (value is not null)
                            {
                                obj[name] = WartOptions.RedactedValue;
                                changed = true;
                            }
                        }
                        else if (value is not null)
                        {
                            changed |= RedactNode(value, keywords);
                        }
                    }
                    break;

                case JsonArray array:
                    foreach (var item in array)
                    {
                        if (item is not null)
                            changed |= RedactNode(item, keywords);
                    }
                    break;
            }

            return changed;
        }
    }
}
