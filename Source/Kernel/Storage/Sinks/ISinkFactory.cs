// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// Defines a factory that can create instances of <see cref="ISink"/> for a specific <see cref="SinkTypeId"/>.
/// </summary>
public interface ISinkFactory
{
    /// <summary>
    /// Gets the <see cref="SinkTypeId"/> that identifies the type of store the factory supports.
    /// </summary>
    SinkTypeId TypeId { get; }

    /// <summary>
    /// Gets whether the sink supports root read models identified by flat composite key parts.
    /// </summary>
    bool SupportsFlatCompositeKeys => false;

    /// <summary>
    /// Checks that the sink can keep times of day as text for the read model.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <param name="readModel">The read model requesting the format.</param>
    /// <param name="sink">The resolved sink configuration.</param>
    /// <returns>A task that completes if the sink supports the format.</returns>
    /// <exception cref="SinkDoesNotSupportTimesOfDayAsText">The sink cannot keep times of day as text.</exception>
    Task EnsureCanKeepTimesOfDayAsText(EventStoreName eventStore, EventStoreNamespaceName @namespace, ReadModelDefinition readModel, SinkName sink) =>
        Task.FromException(new SinkDoesNotSupportTimesOfDayAsText(readModel.Identifier, TypeId));

    /// <summary>
    /// Create a <see cref="ISink"/> for a specific <see cref="ReadModelDefinition"/>.
    /// </summary>
    /// <param name="eventStore"><see cref="EventStoreName"/> the sink is for.</param>
    /// <param name="namespace"><see cref="EventStoreNamespaceName"/> the sink is for.</param>
    /// <param name="readModel"><see cref="ReadModelDefinition"/> to create for.</param>
    /// <returns>A new instance of <see cref="ISink"/> for the <see cref="ReadModelDefinition"/>.</returns>
    ISink CreateFor(EventStoreName eventStore, EventStoreNamespaceName @namespace, ReadModelDefinition readModel);

    /// <summary>
    /// Create a <see cref="ISink"/> for a specific <see cref="ReadModelDefinition"/>, stored to a named sink configuration.
    /// </summary>
    /// <param name="eventStore"><see cref="EventStoreName"/> the sink is for.</param>
    /// <param name="namespace"><see cref="EventStoreNamespaceName"/> the sink is for.</param>
    /// <param name="readModel"><see cref="ReadModelDefinition"/> to create for.</param>
    /// <param name="sink">The <see cref="SinkName"/> of the configuration to connect to; <see cref="SinkName.Default"/> is the kernel's own connection.</param>
    /// <returns>A new instance of <see cref="ISink"/> for the <see cref="ReadModelDefinition"/>.</returns>
    /// <exception cref="SinkTypeDoesNotSupportNamedConfigurations">Thrown when the factory cannot connect to a named configuration.</exception>
    ISink CreateFor(EventStoreName eventStore, EventStoreNamespaceName @namespace, ReadModelDefinition readModel, SinkName sink) =>
        sink.IsDefault ? CreateFor(eventStore, @namespace, readModel) : throw new SinkTypeDoesNotSupportNamedConfigurations(TypeId, sink);

    /// <summary>
    /// Gets provenance from the same physical database as the named or default sink.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <param name="sink">The sink configuration.</param>
    /// <param name="containerName">The destination to validate before acquiring an ordinary sink.</param>
    /// <returns>The database-local marker storage.</returns>
    ISinkProvenanceStorage GetProvenance(EventStoreName eventStore, EventStoreNamespaceName @namespace, SinkName sink, ReadModelContainerName? containerName = null) =>
        SinkProvenanceExemptions.For(TypeId);
}
