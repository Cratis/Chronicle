// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Storage.Graphs;

namespace Cratis.Chronicle.Storage.Sinks.Overlays;

/// <summary>
/// Represents the <see cref="ISinks"/> of an origin branches fork from - main or a rehearsal - keeping the version every
/// open branch must see before an instance is changed after the branch's fork point.
/// </summary>
/// <param name="inner">The <see cref="ISinks"/> of the origin.</param>
/// <param name="origin">The <see cref="EventStoreNamespaceName"/> of the origin: a namespace, or the scoped namespace of a rehearsal.</param>
/// <param name="eventStore">Provides the <see cref="IEventStoreStorage"/> of the event store, resolved when a sink writes.</param>
/// <param name="snapshots">The <see cref="ISnapshotBranches"/> telling which branches forked before an event.</param>
/// <remarks>
/// Graph sinks are not branched, so they are returned as they are.
/// </remarks>
public class SnapshotSinks(ISinks inner, EventStoreNamespaceName origin, Func<IEventStoreStorage> eventStore, ISnapshotBranches snapshots) : ISinks
{
    /// <inheritdoc/>
    public bool SupportsFlatCompositeKeys(ReadModelDefinition readModel) => inner.SupportsFlatCompositeKeys(readModel);

    /// <inheritdoc/>
    public bool HasType(SinkTypeId typeId) => inner.HasType(typeId);

    /// <inheritdoc/>
    public ISinkProvenanceStorage GetProvenance(ReadModelDefinition readModel) => inner.GetProvenance(readModel);

    /// <inheritdoc/>
    public async Task<ISink> GetFor(ReadModelDefinition readModel) => Snapshot(await inner.GetFor(readModel), readModel);

    /// <inheritdoc/>
    public async Task<ISink> GetWithoutProvisioning(ReadModelDefinition readModel) => Snapshot(await inner.GetWithoutProvisioning(readModel), readModel);

    /// <inheritdoc/>
    /// <remarks>
    /// An explicit container is an occurrence of the read model, which branches do not see through to, so it is returned as it is.
    /// </remarks>
    public Task<ISink> GetFor(ReadModelDefinition readModel, ReadModelContainerName container) => inner.GetFor(readModel, container);

    /// <inheritdoc/>
    public Task<IGraphSink> GetGraphFor(ReadModelDefinition readModel) => inner.GetGraphFor(readModel);

    SnapshotSink Snapshot(ISink sink, ReadModelDefinition readModel) =>
        new(sink, eventStore().EventStore, origin, snapshots, scope => new BranchSinks(scope, eventStore).OverlayFor(readModel));
}
