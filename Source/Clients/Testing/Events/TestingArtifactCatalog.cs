// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Chronicle.Reducers;
using Cratis.Chronicle.Testing.EventSequences;

namespace Cratis.Chronicle.Testing.Events;

/// <summary>
/// Holds what discovery produced for a catalog, as templates that a store copies instead of sharing.
/// </summary>
internal sealed class TestingArtifactCatalog
{
    readonly Entry<EventTypesDiscovery> _eventTypes = new();
    readonly Entry<EventSources.EventSources.Discovery> _eventSources = new();
    readonly Entry<EventTypeSeed> _seed = new();
    readonly Entry<ImmutableList<ReducerDescriptor>> _reducers = new();
    readonly Entry<ImmutableList<IConstraintDefinition>> _attributeConstraints = new();
    readonly ConditionalWeakTable<JsonSerializerOptions, CachedFluentProjectionDefinitionsSource> _fluentSources = new();
    readonly CachedFluentProjectionDefinitionsSource _defaultFluentSource = new();

    readonly ConcurrentDictionary<Type, Entry<ProjectionDefinitionTemplate>> _scenarioModelBound = new();
    readonly ConcurrentDictionary<Type, Entry<ProjectionDefinitionTemplate>> _defaultScenarioFluent = new();
    readonly ConditionalWeakTable<JsonSerializerOptions, ConcurrentDictionary<Type, Entry<ProjectionDefinitionTemplate>>> _scenarioFluent = new();

    /// <summary>
    /// Gets the source that serves model-bound definitions from the cache.
    /// </summary>
    internal IModelBoundProjectionsSource ModelBoundSource { get; } = new CachedModelBoundProjectionsSource();

    /// <summary>
    /// Gets the source of fluent definitions built under equivalent serialization settings.
    /// </summary>
    /// <param name="options">The global override, if one is configured.</param>
    /// <returns>The source of store-local projection definitions.</returns>
    internal IFluentProjectionDefinitionsSource GetFluentSource(JsonSerializerOptions? options) => options is null
        ? _defaultFluentSource
        : _fluentSources.GetValue(options, static _ => new());

    /// <summary>
    /// Gets an isolated definition for the read-model fold, before store registration policies are applied.
    /// </summary>
    /// <param name="type">The model-bound model type or fluent projection type.</param>
    /// <param name="fluent">Whether the definition is from fluent discovery.</param>
    /// <param name="options">The fluent serialization settings, if configured.</param>
    /// <param name="discover">Builds the definition when unavailable.</param>
    /// <returns>The scenario's definition.</returns>
    internal ProjectionDefinition GetScenarioProjection(Type type, bool fluent, JsonSerializerOptions? options, Func<ProjectionDefinition> discover)
    {
        var definitions = _scenarioModelBound;
        if (fluent)
        {
            definitions = options is null ? _defaultScenarioFluent : _scenarioFluent.GetValue(options, static _ => new());
        }

        return definitions.GetOrAdd(type, static _ => new()).Get(() => new(discover())).Copy();
    }

    /// <summary>
    /// Discovers the event types for the registry, or adopts what an equivalent registry discovered before.
    /// </summary>
    /// <param name="eventTypes">The registry of the store being constructed.</param>
    internal void DiscoverEventTypes(EventTypes eventTypes)
    {
        var built = false;
        var captured = _eventTypes.Get(() =>
        {
            eventTypes.Discover().GetAwaiter().GetResult();
            built = true;
            return eventTypes.CaptureDiscovery();
        });
        if (!built)
        {
            eventTypes.AdoptDiscovery(captured).GetAwaiter().GetResult();
        }
    }

    /// <summary>
    /// Populates a store-local event source registry with the shared lookups.
    /// </summary>
    /// <param name="registry">The event-source registry.</param>
    internal void DiscoverEventSources(EventSources.EventSources registry) => registry.AdoptDiscovery(_eventSources.Get(() =>
    {
        registry.Discover().GetAwaiter().GetResult();
        return registry.CaptureDiscovery();
    }));

    /// <summary>
    /// Gets the immutable kernel seed.
    /// </summary>
    /// <param name="compute">Discovers the seed when it is not already available.</param>
    /// <returns>The shared seed.</returns>
    internal EventTypeSeed GetSeed(Func<EventTypeSeed> compute) => _seed.Get(compute);

    /// <summary>
    /// Gets only reducer descriptors, never handlers or instances.
    /// </summary>
    /// <param name="discover">Discovers the descriptors when unavailable.</param>
    /// <returns>The descriptor list.</returns>
    internal IReadOnlyList<ReducerDescriptor> GetReducerDescriptors(Func<IReadOnlyList<ReducerDescriptor>> discover) => _reducers.Get(() => [.. discover()]);

    /// <summary>
    /// Gets constraints built from attributes, not from activated instances.
    /// </summary>
    /// <param name="discover">Discovers and freezes the definitions when unavailable.</param>
    /// <returns>The immutable definitions.</returns>
    internal ImmutableList<IConstraintDefinition> GetAttributeConstraints(Func<ImmutableList<IConstraintDefinition>> discover) => _attributeConstraints.Get(discover);

    sealed class Entry<T>
        where T : class
    {
        readonly Lock _sync = new();
        T? _value;

        internal T Get(Func<T> discover)
        {
            var value = Volatile.Read(ref _value);
            if (value is not null) return value;
            lock (_sync)
            {
                if (_value is null) Volatile.Write(ref _value, discover());
                return _value;
            }
        }
    }
}
