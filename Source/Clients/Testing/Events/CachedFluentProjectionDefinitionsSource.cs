// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.Testing.Events;

/// <summary>
/// Caches only serialized wire definitions, never projection instances or mutable builders.
/// </summary>
internal sealed class CachedFluentProjectionDefinitionsSource : IFluentProjectionDefinitionsSource
{
    readonly Lock _sync = new();
    readonly Dictionary<EventGenerationDelivery, Definitions> _byDelivery = [];

    /// <inheritdoc/>
    public (Dictionary<Type, ProjectionDefinition> Definitions, Dictionary<Type, Exception> Failures, Dictionary<Type, string> ContainerNames) Get(
        EventGenerationDelivery delivery,
        Func<(Dictionary<Type, ProjectionDefinition> Definitions, Dictionary<Type, Exception> Failures, Dictionary<Type, string> ContainerNames)> discover)
    {
        Definitions cached;
        lock (_sync)
        {
            if (!_byDelivery.TryGetValue(delivery, out cached!))
            {
                var result = discover();
                if (result.Failures.Count == 0)
                {
                    _byDelivery.Add(delivery, new(
                        result.Definitions.ToFrozenDictionary(pair => pair.Key, pair => new ProjectionDefinitionTemplate(pair.Value)),
                        result.ContainerNames.ToFrozenDictionary()));
                }

                return result;
            }
        }

        return (cached.Wire.ToDictionary(pair => pair.Key, pair => pair.Value.Copy()), [], cached.Names.ToDictionary());
    }

    sealed record Definitions(FrozenDictionary<Type, ProjectionDefinitionTemplate> Wire, FrozenDictionary<Type, string> Names);
}
