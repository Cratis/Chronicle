// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Storage.Graphs;

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// Defines a system for working with available <see cref="ISink">projection sinks</see>.
/// </summary>
public interface ISinks
{
    /// <summary>
    /// Checks flat composite key support without creating, initializing, or provisioning a sink.
    /// </summary>
    /// <param name="readModel">The read model whose resolved sink is checked.</param>
    /// <returns>Whether the sink factory supports flat composite keys.</returns>
    bool SupportsFlatCompositeKeys(ReadModelDefinition readModel) => false;

    /// <summary>
    /// Checks that the read model's sink can keep times of day as text.
    /// </summary>
    /// <param name="readModel">The read model requesting the format.</param>
    /// <returns>A task that completes if the sink supports the format.</returns>
    /// <exception cref="SinkDoesNotSupportTimesOfDayAsText">The sink cannot keep times of day as text.</exception>
    /// <exception cref="UnknownSink">The resolved sink type is not registered.</exception>
    /// <exception cref="UnknownSinkName">The named sink is not configured.</exception>
    /// <exception cref="SinkConfigurationIsForAnotherKindOfReadModel">The named sink does not serve this kind of read model.</exception>
    Task EnsureCanKeepTimesOfDayAsText(ReadModelDefinition readModel) =>
        Task.FromException(new SinkDoesNotSupportTimesOfDayAsText(readModel.Identifier, readModel.Sink.Type));

    /// <summary>
    /// Check if there is a <see cref="ISink"/> of a specific <see cref="SinkTypeId"/> and <see cref="SinkConfigurationId"/>  registered in the system.
    /// </summary>
    /// <param name="typeId"><see cref="SinkTypeId"/> to check for.</param>
    /// <returns>True if it exists, false if not.</returns>
    bool HasType(SinkTypeId typeId);

    /// <summary>
    /// Resolves the database-local provenance independently of the sink instance cache.
    /// </summary>
    /// <param name="readModel">The sink destination.</param>
    /// <returns>The marker storage.</returns>
    /// <exception cref="NotSupportedException">The provider cannot resolve database provenance.</exception>
    ISinkProvenanceStorage GetProvenance(ReadModelDefinition readModel) =>
        throw new NotSupportedException("Read-model storage is not available.");

    /// <summary>
    /// Get a <see cref="ISink"/> of a specific <see cref="SinkTypeId"/>.
    /// </summary>
    /// <param name="readModel"><see cref="ReadModelDefinition"/> to get for.</param>
    /// <returns><see cref="ISink"/> instance.</returns>
    Task<ISink> GetFor(ReadModelDefinition readModel);

    /// <summary>
    /// Get a <see cref="ISink"/> for reading an occurrence, without creating any storage or indexes for it.
    /// </summary>
    /// <param name="readModel"><see cref="ReadModelDefinition"/> to get for.</param>
    /// <returns><see cref="ISink"/> instance.</returns>
    /// <remarks>
    /// The sink is shared with <see cref="GetFor(ReadModelDefinition)"/>, which initializes it when it is first asked for.
    /// </remarks>
    Task<ISink> GetWithoutProvisioning(ReadModelDefinition readModel);

    /// <summary>
    /// Get a <see cref="ISink"/> that writes to an explicit destination container instead of the read model's own container.
    /// </summary>
    /// <param name="readModel"><see cref="ReadModelDefinition"/> to get for.</param>
    /// <param name="container">The <see cref="ReadModelContainerName"/> the sink addresses.</param>
    /// <returns><see cref="ISink"/> instance.</returns>
    /// <remarks>
    /// A distinct container yields a distinct sink instance, so no mode (replay, bulk) is shared with the sink
    /// for the read model's own container. Used by materialization generations, each writing only to its own destination.
    /// </remarks>
    Task<ISink> GetFor(ReadModelDefinition readModel, ReadModelContainerName container);

    /// <summary>
    /// Get a <see cref="IGraphSink"/> for a graph read model.
    /// </summary>
    /// <param name="readModel"><see cref="ReadModelDefinition"/> of the graph read model.</param>
    /// <returns><see cref="IGraphSink"/> instance, with its schema ensured.</returns>
    Task<IGraphSink> GetGraphFor(ReadModelDefinition readModel);
}
