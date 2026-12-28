// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Generations;
using Cratis.Chronicle.Storage.Sinks;
using EngineProjection = Cratis.Chronicle.Projections.Engine.IProjection;

namespace Cratis.Chronicle.Projections.Engine.Pipelines;

/// <summary>
/// Defines a system for working with <see cref="IProjectionPipeline">projection pipelines</see>.
/// </summary>
public interface IProjectionPipelineManager
{
    /// <summary>Tries to find a live pipeline and the graph it owns without compiling or replacing either.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The event store namespace.</param>
    /// <param name="id">The projection identifier.</param>
    /// <param name="binding">The pipeline and its graph, if registered.</param>
    /// <returns>Whether the pipeline exists.</returns>
    bool TryGetFor(EventStoreName eventStore, EventStoreNamespaceName @namespace, ProjectionId id, [NotNullWhen(true)] out ProjectionPipelineBinding? binding);

    /// <summary>Finds only the current binding, not an evicted binding still draining a session.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The event store namespace.</param>
    /// <param name="id">The projection identifier.</param>
    /// <param name="binding">The current binding, if registered.</param>
    /// <returns>Whether a current binding exists.</returns>
    bool TryGetCurrent(EventStoreName eventStore, EventStoreNamespaceName @namespace, ProjectionId id, [NotNullWhen(true)] out ProjectionPipelineBinding? binding);

    /// <summary>Acquires the pipeline and the exact compiled graph it owns.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The event store namespace.</param>
    /// <param name="projection">The compiled graph to acquire a pipeline for.</param>
    /// <param name="isCurrent">Optional check that the definitions still match the local registration.</param>
    /// <returns>The accepted binding.</returns>
    Task<ProjectionPipelineBinding> GetBindingFor(EventStoreName eventStore, EventStoreNamespaceName @namespace, EngineProjection projection, Func<bool>? isCurrent = null);

    /// <summary>
    /// Create a projection pipeline for a given <see cref="EngineProjection"/>.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the pipeline is for.</param>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> the pipeline is for.</param>
    /// <param name="projection"><see cref="EngineProjection"/> the pipeline is for.</param>
    /// <returns>The <see cref="IProjectionPipeline"/> instance.</returns>
    Task<IProjectionPipeline> GetFor(EventStoreName eventStore, EventStoreNamespaceName @namespace, EngineProjection projection);

    /// <summary>
    /// Create a projection pipeline that builds a specific materialization generation into its own destination.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the pipeline is for.</param>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> the pipeline is for.</param>
    /// <param name="projection"><see cref="EngineProjection"/> the pipeline is for.</param>
    /// <param name="generation">The <see cref="MaterializationGenerationIdentity"/> the pipeline builds.</param>
    /// <returns>The <see cref="IProjectionPipeline"/> instance.</returns>
    /// <remarks>
    /// The pipeline, its handle lock, its futures and its changesets are keyed by the generation, and its sink addresses
    /// the generation's destination explicitly. It never uses the sink's replay mode.
    /// </remarks>
    Task<IProjectionPipeline> GetFor(EventStoreName eventStore, EventStoreNamespaceName @namespace, EngineProjection projection, MaterializationGenerationIdentity generation);

    /// <summary>
    /// Create a projection pipeline that writes to the supplied sink instead of the projection's own.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the pipeline is for.</param>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> the pipeline is for.</param>
    /// <param name="projection"><see cref="EngineProjection"/> the pipeline is for.</param>
    /// <param name="sink">The <see cref="ISink"/> the pipeline reads and writes through.</param>
    /// <returns>The <see cref="IProjectionPipeline"/> instance.</returns>
    /// <remarks>
    /// The pipeline is never cached, so every call returns a new instance, and it never evicts or replaces the pipeline
    /// that serves live events. Sinks is not consulted, so the live sink and its replay mode are untouched.
    /// </remarks>
    IProjectionPipeline CreateIsolated(EventStoreName eventStore, EventStoreNamespaceName @namespace, EngineProjection projection, ISink sink);

    /// <summary>
    /// Evict any projection pipeline for a specific projection identifier.
    /// </summary>
    /// <param name="eventStore"><see cref="EventStoreName"/> the projection is for.</param>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> the projection is for.</param>
    /// <param name="id"><see cref="ProjectionId"/> of the projection to evict.</param>
    void EvictFor(EventStoreName eventStore, EventStoreNamespaceName @namespace, ProjectionId id);

    /// <summary>
    /// Evict any projection pipeline for a specific materialization generation.
    /// </summary>
    /// <param name="eventStore"><see cref="EventStoreName"/> the projection is for.</param>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> the projection is for.</param>
    /// <param name="generation">The <see cref="MaterializationGenerationIdentity"/> to evict.</param>
    void EvictFor(EventStoreName eventStore, EventStoreNamespaceName @namespace, MaterializationGenerationIdentity generation);

    /// <summary>
    /// Clears all cached projection pipelines.
    /// </summary>
    void Clear();
}
