// (c) 2026 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE.txt for details)
using Microsoft.AspNetCore.Http;
using System.Collections.Concurrent;

namespace WART_Core.Middleware
{
    /// <summary>
    /// Keeps track of the URL paths where WART hubs are mapped, so that authentication
    /// handlers can recognise hub requests even before endpoint routing has run.
    /// </summary>
    internal sealed class WartHubPathRegistry
    {
        private readonly ConcurrentDictionary<string, byte> _paths = new(System.StringComparer.OrdinalIgnoreCase);

        public void Add(string path)
        {
            if (!string.IsNullOrWhiteSpace(path))
                _paths.TryAdd(path, 0);
        }

        public bool IsHubPath(PathString requestPath)
        {
            foreach (var path in _paths.Keys)
            {
                if (requestPath.StartsWithSegments(path))
                    return true;
            }

            return false;
        }
    }
}
