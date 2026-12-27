// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Storage.Branches;
using Cratis.Chronicle.Storage.Graphs;

namespace Cratis.Chronicle.Storage.Sinks.Overlays;

/// <summary>
/// Represents the <see cref="ISinks"/> of a rehearsal or branch: every read model overlays its origin.
/// </summary>
/// <remarks>
/// <para>
/// The read models of a rehearsal or branch live next to those of the namespace, in collections or tables named
/// '{container}~{suffix}', so an application can overlay them in one query. Each sink reads through to the origin - the
/// namespace, or the rehearsal for a branch of a rehearsal - and writes only to its own container, copying an origin
/// instance on first write and recording removals as tombstones. The tombstones are kept with the rest of what the
/// rehearsal or branch stores in its event store database, so they go when it is merged or ended.
/// </para>
/// <para>
/// The sinks of main and of a rehearsal, the origins branches fork from, keep the version a branch must see before they
/// change an instance after its fork point (see <see cref="SnapshotSinks"/>). The own containers are written beneath
/// that, since changing them changes neither main nor the rehearsal.
/// </para>
/// </remarks>
/// <param name="scope">The <see cref="BranchScope"/> the sinks belong to.</param>
/// <param name="eventStore">Provides the <see cref="IEventStoreStorage"/> of the event store, resolved when a sink is asked for.</param>
public class BranchSinks(BranchScope scope, Func<IEventStoreStorage> eventStore) : ISinks
{
    readonly ConcurrentDictionary<string, OverlayReplay> _replays = new(StringComparer.Ordinal);

    IEventStoreNamespaceStorage Namespace => eventStore().GetNamespace(scope.Namespace);

    /// <summary>
    /// Gets the sinks the own containers are written through: the namespace's, beneath what it keeps for its branches.
    /// </summary>
    /// <remarks>
    /// Writing an own container is no change of the namespace. Through the namespace's <see cref="SnapshotSinks"/> it
    /// would keep versions for the namespace's branches - this branch among them - under this scope's container name,
    /// leaving tombstones of other scopes and empty doubly suffixed containers behind.
    /// </remarks>
    ISinks Own => Namespace.Sinks is SnapshotSinks snapshots ? snapshots.Inner : Namespace.Sinks;
    ISinks Origin => eventStore().GetNamespace(scope.OriginNamespace).Sinks;
    IBranchTombstoneStorage Tombstones => eventStore().GetNamespace(scope.ScopedNamespace).BranchTombstones;

    /// <summary>
    /// Create the <see cref="ISinks"/> for a namespace: overlaying sinks for a rehearsal or branch, otherwise the namespace's own.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/>, possibly addressing a rehearsal or branch.</param>
    /// <param name="createForNamespace">Creates the <see cref="ISinks"/> of a namespace that is not a rehearsal or branch.</param>
    /// <param name="eventStore">Provides the <see cref="IEventStoreStorage"/> of the event store.</param>
    /// <param name="snapshots">The <see cref="ISnapshotBranches"/> telling main and rehearsals which branches forked from them, or null when branches are not tracked.</param>
    /// <returns>The <see cref="ISinks"/>.</returns>
    public static ISinks For(
        EventStoreNamespaceName @namespace,
        Func<EventStoreNamespaceName, ISinks> createForNamespace,
        Func<IEventStoreStorage> eventStore,
        ISnapshotBranches? snapshots = null)
    {
        if (!BranchScope.TryParse(@namespace, out var scope))
        {
            var sinks = createForNamespace(@namespace);
            return snapshots is null ? sinks : new SnapshotSinks(sinks, @namespace, eventStore, snapshots);
        }

        var branchSinks = new BranchSinks(scope, eventStore);
        return snapshots is null || scope.IsBranch ? branchSinks : new SnapshotSinks(branchSinks, @namespace, eventStore, snapshots);
    }

    /// <inheritdoc/>
    public bool SupportsFlatCompositeKeys(ReadModelDefinition readModel) => Own.SupportsFlatCompositeKeys(readModel);

    /// <inheritdoc/>
    public Task EnsureCanKeepTimesOfDayAsText(ReadModelDefinition readModel) => Own.EnsureCanKeepTimesOfDayAsText(readModel);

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

    /// <summary>
    /// Get the overlay of a read model of the rehearsal or branch, for keeping the versions its origin is about to change.
    /// </summary>
    /// <param name="readModel">The <see cref="ReadModelDefinition"/> as main has it.</param>
    /// <returns>The <see cref="OverlaySink"/>.</returns>
    public Task<OverlaySink> OverlayFor(ReadModelDefinition readModel) => Overlay(readModel, provision: true, readsAtForkPoint: false);

    async Task<ISink> Overlay(ReadModelDefinition readModel, bool provision) => await Overlay(readModel, provision, readsAtForkPoint: true);

    async Task<OverlaySink> Overlay(ReadModelDefinition readModel, bool provision, bool readsAtForkPoint)
    {
        var suffixed = Suffixed(readModel);
        var own = provision ? await Own.GetFor(suffixed) : await Own.GetWithoutProvisioning(suffixed);
        var origin = provision ? await Origin.GetFor(readModel) : await Origin.GetWithoutProvisioning(readModel);
        var forkPoint = readsAtForkPoint ? await ForkPointOfBranchOfMain(readModel) : null;
        return new OverlaySink(
            own,
            origin,
            new OverlayTombstones(Tombstones, scope.Suffix, readModel.ContainerName),
            forkPoint,
            live: scope.IsRehearsal,
            replay: _replays.GetOrAdd(readModel.ContainerName.Value, _ => new()),
            isReplayable: () => EventLogReadModels.IsBuiltFromEventLog(eventStore(), readModel));
    }

    /// <summary>
    /// Get the fork point a branch of main reads main at. Instances main keeps carry main's sequence numbers, so they can
    /// be compared with it; through a rehearsal they could carry either numbering, so a branch of a rehearsal relies on
    /// the versions kept for it alone.
    /// </summary>
    /// <param name="readModel">The <see cref="ReadModelDefinition"/> being read.</param>
    /// <returns>The fork point, or null for a rehearsal, a branch of a rehearsal, a read model not built from the event log or a branch that is no longer open.</returns>
    async Task<Concepts.Events.EventSequenceNumber?> ForkPointOfBranchOfMain(ReadModelDefinition readModel)
    {
        if (!scope.IsBranch || scope.Rehearsal is not null || !await EventLogReadModels.IsBuiltFromEventLog(eventStore(), readModel))
        {
            return null;
        }

        var branch = (await Namespace.Branches.GetOpen()).FirstOrDefault(scope.Describes);
        return branch?.ForkPoint;
    }

    ReadModelDefinition Suffixed(ReadModelDefinition readModel) =>
        readModel with { ContainerName = new ReadModelContainerName(scope.Suffix.Apply(readModel.ContainerName.Value)) };
}
