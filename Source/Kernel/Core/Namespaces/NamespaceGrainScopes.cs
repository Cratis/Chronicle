// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Seeding;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Recommendations;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Extracts namespace scopes using the grain storage providers' key formats.</summary>
internal static class NamespaceGrainScopes
{
    /// <summary>Gets the namespace scope of an observer grain.</summary>
    /// <param name="grainId">The grain identifier.</param>
    /// <returns>The event store and namespace, or null when the key is not namespace scoped.</returns>
    internal static (EventStoreName Store, EventStoreNamespaceName Namespace)? Observer(GrainId grainId) =>
        Parse(grainId.Key.ToString(), static text =>
        {
            var key = ObserverKey.Parse(text);
            return (key.EventStore, key.Namespace);
        });

    /// <summary>Gets the namespace scope of a recommendation grain.</summary>
    /// <param name="grainId">The grain identifier.</param>
    /// <returns>The event store and namespace, or null when the key is not namespace scoped.</returns>
    internal static (EventStoreName Store, EventStoreNamespaceName Namespace)? Recommendation(GrainId grainId) =>
        ParseExtension(grainId, static text =>
        {
            var key = (RecommendationKey)text;
            return (key.EventStore, key.Namespace);
        });

    /// <summary>Gets the namespace scope of a projection futures grain.</summary>
    /// <param name="grainId">The grain identifier.</param>
    /// <returns>The event store and namespace, or null when the key is not namespace scoped.</returns>
    internal static (EventStoreName Store, EventStoreNamespaceName Namespace)? ProjectionFutures(GrainId grainId) =>
        Parse(grainId.Key.ToString(), static text =>
        {
            var key = ProjectionFuturesKey.Parse(text);
            return (key.EventStore, key.Namespace);
        });

    /// <summary>Gets the namespace scope of a read model replay manager grain.</summary>
    /// <param name="grainId">The grain identifier.</param>
    /// <returns>The event store and namespace, or null when the key is not namespace scoped.</returns>
    internal static (EventStoreName Store, EventStoreNamespaceName Namespace)? ReadModelReplayManager(GrainId grainId) =>
        Parse(grainId.Key.ToString(), static text =>
        {
            var key = ReadModelReplayManagerGrainKey.Parse(text);
            return (key.EventStore, key.Namespace);
        });

    /// <summary>Gets the namespace scope of an event seeding grain.</summary>
    /// <param name="grainId">The grain identifier.</param>
    /// <returns>The event store and namespace, or null when the key is not namespace scoped.</returns>
    internal static (EventStoreName Store, EventStoreNamespaceName Namespace)? EventSeeding(GrainId grainId) =>
        Parse(grainId.Key.ToString(), static text =>
        {
            var key = EventSeedingKey.Parse(text);
            return key.IsGlobal ? (null, null) : (key.EventStore, key.Namespace);
        });

    /// <summary>Gets the namespace scope of an import grain.</summary>
    /// <param name="grainId">The grain identifier.</param>
    /// <returns>The event store and namespace, or null when the key is not namespace scoped.</returns>
    internal static (EventStoreName Store, EventStoreNamespaceName Namespace)? Imports(GrainId grainId) =>
        Parse(grainId.Key.ToString(), static text =>
        {
            var key = ImportKey.Parse(text);
            return (key.EventStore, key.Namespace);
        });

    /// <summary>Gets the namespace scope of a job grain.</summary>
    /// <param name="grainId">The grain identifier.</param>
    /// <returns>The event store and namespace, or null when the key is not namespace scoped.</returns>
    internal static (EventStoreName Store, EventStoreNamespaceName Namespace)? Job(GrainId grainId) =>
        ParseExtension(grainId, static text =>
        {
            var key = (JobKey)text;
            return (key.Scope, key.Namespace);
        });

    /// <summary>Gets the namespace scope of a job step grain.</summary>
    /// <param name="grainId">The grain identifier.</param>
    /// <returns>The event store and namespace, or null when the key is not namespace scoped.</returns>
    internal static (EventStoreName Store, EventStoreNamespaceName Namespace)? JobStep(GrainId grainId) =>
        ParseExtension(grainId, static text =>
        {
            var key = (JobStepKey)text;
            return (key.Scope, key.Namespace);
        });

    static (EventStoreName Store, EventStoreNamespaceName Namespace)? ParseExtension(
        GrainId grainId,
        Func<string, (EventStoreName? Store, EventStoreNamespaceName? Namespace)> parse) =>
        grainId.TryGetGuidKey(out _, out var extension) && !string.IsNullOrEmpty(extension) ? Parse(extension, parse) : null;

    static (EventStoreName Store, EventStoreNamespaceName Namespace)? Parse(
        string text,
        Func<string, (EventStoreName? Store, EventStoreNamespaceName? Namespace)> parse)
    {
        try
        {
            var (store, @namespace) = parse(text);
            return store is null || @namespace is null || string.IsNullOrEmpty(store.Value) || string.IsNullOrEmpty(@namespace.Value)
                ? null
                : (store, @namespace);
        }
        catch (Exception exception) when (exception is not (OutOfMemoryException or InsufficientExecutionStackException or AccessViolationException))
        {
            // Preserve the underlying provider's handling of malformed keys.
            return null;
        }
    }
}
