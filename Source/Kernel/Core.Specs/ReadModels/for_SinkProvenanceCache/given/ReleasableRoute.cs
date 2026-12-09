// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.ReadModels.for_SinkProvenanceCache.given;

/// <summary>
/// Constructs the internal provider key without adding a production friend assembly or needing MongoDB.
/// </summary>
internal static class ReleasableRoute
{
    static readonly Type _routeType = typeof(SinkProvenanceCache).Assembly.GetType("Cratis.Chronicle.Storage.Sinks.SinkProvenanceRoute", throwOnError: true)!;

    internal static object Create(string key, CancellationToken lifetime, Func<bool>? releaseStarted = null) =>
        Activator.CreateInstance(_routeType, key, lifetime, releaseStarted)!;
}
