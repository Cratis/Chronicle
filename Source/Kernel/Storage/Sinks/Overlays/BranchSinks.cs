// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Storage.Graphs;

namespace Cratis.Chronicle.Storage.Sinks.Overlays;

/// <summary>
/// Represents the <see cref="ISinks"/> of a rehearsal or branch: every read model overlays its origin.
/// </summary>
/// <remarks>
/// The read models of a rehearsal or branch live next to those of the namespace, in collections or tables named
/// '{container}~{suffix}', so an application can overlay them in one query. Each sink reads through to the origin - the
/// namespace, or the rehearsal for a branch of a rehearsal - and writes only to its own container, copying an origin
/// instance on first write and recording removals as tombstones.
/// </remarks>
/// <param name="scope">The <see cref="BranchScope"/> the sinks belong to.</param>
/// <param name="eventStore">Provides the <see cref="IEventStoreStorage"/> of the event store, resolved when a sink is asked for.</param>
public class BranchSinks(BranchScope scope, Func<IEventStoreStorage> eventStore) : ISinks
{
    IEventStoreNamespaceStorage Namespace => eventStore().GetNamespace(scope.Namespace);
    ISinks Own => Namespace.Sinks;
    ISinks Origin => eventStore().GetNamespace(scope.OriginNamespace).Sinks;

    /// <summary>
    /// Create the <see cref="ISinks"/> for a namespace: overlaying sinks for a rehearsal or branch, otherwise the namespace's own.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/>, possibly addressing a rehearsal or branch.</param>
    /// <param name="createForNamespace">Creates the <see cref="ISinks"/> of a namespace that is not a rehearsal or branch.</param>
    /// <param name="eventStore">Provides the <see cref="IEventStoreStorage"/> of the event store.</param>
    /// <returns>The <see cref="ISinks"/>.</returns>
    public static ISinks For(EventStoreNamespaceName @namespace, Func<EventStoreNamespaceName, ISinks> createForNamespace, Func<IEventStoreStorage> eventStore) =>
        BranchScope.TryParse(@namespace, out var scope) ? new BranchSinks(scope, eventStore) : createForNamespace(@namespace);

    /// <inheritdoc/>
    public bool SupportsFlatCompositeKeys(ReadModelDefinition readModel) => Own.SupportsFlatCompositeKeys(readModel);

    /// <inheritdoc/>
    public bool HasType(SinkTypeId typeId) => Own.HasType(typeId);

    /// <inheritdoc/>
    public ISinkProvenanceStorage GetProvenance(ReadModelDefinition readModel) => Own.GetProvenance(Suffixed(readModel));

    /// <inheritdoc/>
    public Task<ISink> GetFor(ReadModelDefinition readModel) => Overlay(readModel, provision: true);

    /// <inheritdoc/>
    public Task<ISink> GetWithoutProvisioning(ReadModelDefinition readModel) => Overlay(readModel, provision: false);

    /// <inheritdoc/>
    public Task<ISink> GetFor(ReadModelDefinition readModel, ReadModelContainerName container) =>
        Overlay(readModel with { ContainerName = container }, provision: true);

    /// <inheritdoc/>
    public Task<IGraphSink> GetGraphFor(ReadModelDefinition readModel) => throw new GraphSinksAreNotBranched(scope, readModel.ContainerName);

    async Task<ISink> Overlay(ReadModelDefinition readModel, bool provision)
    {
        var suffixed = Suffixed(readModel);
        var own = provision ? await Own.GetFor(suffixed) : await Own.GetWithoutProvisioning(suffixed);
        var origin = provision ? await Origin.GetFor(readModel) : await Origin.GetWithoutProvisioning(readModel);
        return new OverlaySink(own, origin, new OverlayTombstones(Namespace.BranchTombstones, scope.Suffix, readModel.ContainerName));
    }

    ReadModelDefinition Suffixed(ReadModelDefinition readModel) =>
        readModel with { ContainerName = new ReadModelContainerName(scope.Suffix.Apply(readModel.ContainerName.Value)) };
}
