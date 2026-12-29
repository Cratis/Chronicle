// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Events.Constraints;
using Cratis.Collections;
using Microsoft.Extensions.Logging;
using Orleans.BroadcastChannel;
using Orleans.Providers;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Represents an implementation of <see cref="IConstraints"/>.
/// </summary>
/// <param name="clusterClient">The <see cref="IClusterClient"/> to use.</param>
/// <param name="constraintIndexes">The <see cref="IConstraintIndexes"/> for rebuilding indexes a change has made stale.</param>
/// <param name="storage">The <see cref="IStorage"/> holding the obligations to rebuild indexes.</param>
/// <param name="logger">The <see cref="ILogger"/> for logging.</param>
/// <param name="telemetry">The optional registration metrics recorder.</param>
/// <param name="clusterReleases">The releases the cluster runs, which decide whether obligations are stored.</param>
/// <param name="timeProvider">The optional <see cref="TimeProvider"/>.</param>
[StorageProvider(ProviderName = WellKnownGrainStorageProviders.Constraints)]
public class Constraints(
    IClusterClient clusterClient,
    IConstraintIndexes constraintIndexes,
    IStorage storage,
    ILogger<Constraints> logger,
    IRegistrationTelemetry? telemetry = null,
    IClusterReleases? clusterReleases = null,
    TimeProvider? timeProvider = null) : Grain<ConstraintsState>, IConstraints
{
    readonly IBroadcastChannelProvider _constraintsChangedChannel = clusterClient.GetBroadcastChannelProvider(WellKnownBroadcastChannelNames.ConstraintsChanged);
    IReadOnlyCollection<IConstraintDefinition> _persisted = [];
    ConstraintsVersion? _version;
    bool _mustReload;

    /// <inheritdoc/>
    public override Task OnActivateAsync(CancellationToken cancellationToken)
    {
        SnapshotPersisted();
        return base.OnActivateAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyCollection<IConstraintDefinition>> GetDefinitions() => Task.FromResult(_persisted);

    /// <inheritdoc/>
    public Task<ConstraintsVersion> GetVersion() =>
        Task.FromResult(_version ??= ConstraintDefinitionComparison.ComputeVersion(_persisted));

    /// <inheritdoc/>
    /// <remarks>
    /// When the registration changes anything, the indexes it has made stale are rebuilt for every event sequence in
    /// every namespace of the event store, independently of which event sequence grains happen to be active. The
    /// definitions are persisted first, because the reindex reads them from storage. Before that, the obligation to rebuild
    /// is stored, so that <see cref="IConstraintReindexReconciler"/> can start the rebuild when this registration does not get to it.
    /// </remarks>
    public async Task Register(IEnumerable<IConstraintDefinition> definitions)
    {
        var clientTelemetry = RegistrationRoute.For(RegistrationKind.Constraints) == RegistrationRoute.Origin.Client ? telemetry : null;
        var outcome = KernelRegistrationOutcome.Failed;
        try
        {
            outcome = await RegisterDefinitions(definitions, clientTelemetry);
        }
        finally
        {
            clientTelemetry?.Outcome(RegistrationKind.Constraints, outcome);
        }
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyCollection<ConstraintReindexObligationId>> GetOwedReindexes()
    {
        // A pass rebuilds for the stored definitions, and event sequences refresh to the ones served here. If these differed,
        // a rebuild could be settled while new events are still indexed for the earlier definition.
        await ReloadIfRequired();
        var eventStore = ConstraintsKey.Parse(this.GetPrimaryKeyString()).EventStore;
        var obligations = await storage.GetEventStore(eventStore).ConstraintReindexObligations.GetAll();
        return [.. obligations.Select(_ => _.Id)];
    }

    static List<ConstraintDefinitionChange> GetConstraintDefinitionChanges(
        IEnumerable<IConstraintDefinition> newDefinitions,
        IEnumerable<(IConstraintDefinition Existing, IConstraintDefinition New)> changedPairs)
    {
        var changes = new List<ConstraintDefinitionChange>();

        foreach (var definition in newDefinitions)
        {
            var requiresReindex = definition is UniqueConstraintDefinition;
            IReadOnlyCollection<ConstraintChangeType> changeTypes = requiresReindex
                ? [ConstraintChangeType.EventAdded, ConstraintChangeType.IndexedPropertiesChanged]
                : [ConstraintChangeType.None];

            changes.Add(new ConstraintDefinitionChange(definition.Name, requiresReindex, changeTypes));
        }

        foreach (var pair in changedPairs)
        {
            var change = pair.New.CompareWith(pair.Existing) ?? ConstraintChange.None;
            changes.Add(new ConstraintDefinitionChange(pair.New.Name, change.RequiresReindex, change.ChangeTypes));
        }

        return changes;
    }

    async Task<KernelRegistrationOutcome> RegisterDefinitions(IEnumerable<IConstraintDefinition> definitions, IRegistrationTelemetry? clientTelemetry)
    {
        var eventStore = ConstraintsKey.Parse(this.GetPrimaryKeyString()).EventStore;
        await ReloadIfRequired();
        var previous = State.Constraints.ToArray();
        IConstraintDefinition[] newDefinitions;
        IConstraintDefinition[] changed;
        List<ConstraintDefinitionChange> changes;
        using (RegistrationTelemetry.StartPhase(clientTelemetry, RegistrationKind.Constraints, RegistrationTelemetry.PhaseName.Detecting, timeProvider))
        {
            var definitionsArray = definitions.ToArray();
            var existing = State.Constraints.Where(current => definitionsArray.Any(d => d.Name == current.Name)).ToArray();
            newDefinitions = definitionsArray.Where(d => existing.All(current => d.Name != current.Name)).ToArray();
            var changedPairs = existing.Join(definitionsArray, e => e.Name, d => d.Name, (e, d) => (Existing: e, New: d))
                .Where(pair => !pair.Existing.Equals(pair.New))
                .ToArray();
            changed = changedPairs.Select(pair => pair.New).ToArray();

            changes = GetConstraintDefinitionChanges(newDefinitions, changedPairs);
        }

        if (newDefinitions.Length == 0 && changed.Length == 0)
        {
            return KernelRegistrationOutcome.Unchanged;
        }

        if (newDefinitions.Length > 0)
        {
            newDefinitions.ForEach(State.Constraints.Add);
        }

        if (changed.Length > 0)
        {
            var updatedConstraints = State.Constraints
                .Where(existing => !changed.Any(c => c.Name == existing.Name))
                .Concat(changed)
                .ToList();

            State.Constraints.Clear();
            updatedConstraints.ForEach(State.Constraints.Add);
        }

        using var applying = RegistrationTelemetry.StartPhase(clientTelemetry, RegistrationKind.Constraints, RegistrationTelemetry.PhaseName.Applying, timeProvider);
        var storesObligations = ConstraintReindexObligationsFloor.IsReached(clusterReleases);
        var obligation = storesObligations
            ? CreateObligation(newDefinitions, changed, previous)
            : null;
        try
        {
            // Stored before the definitions: once they are, a repeated registration finds nothing changed, and nothing
            // else knows that a rebuild is owed.
            if (obligation is not null)
            {
                await storage.GetEventStore(eventStore).ConstraintReindexObligations.Save(obligation);
            }

            await WriteStateAsync();
        }
        catch
        {
            // Nothing is rebuilt now. The in-memory definitions must not stay as they are, or a retried registration would
            // find nothing changed and never persist or rebuild at all.
            if (storesObligations)
            {
                // The definitions are stored one by one, so some may be stored already. The obligation is kept: it covers
                // those, and owes nothing for the others. Going back to the definitions from before would let the next
                // registration write them over the stored ones, without an obligation to rebuild for them.
                await ReloadAfterFailedWrite(eventStore);
            }
            else
            {
                // Without an obligation, only a retry that finds the change again rebuilds for what is stored already.
                State.Constraints.Clear();
                previous.ForEach(State.Constraints.Add);
            }

            throw;
        }

        SnapshotPersisted();

        // From here on the definitions are persisted, and a retried registration would find nothing changed. So
        // nothing may prevent the rebuild from starting, and nothing may fail the registration.
        try
        {
            await ConstraintsChanged(changes);
        }
        catch (Exception ex)
        {
            logger.FailedPublishingConstraintsChanged(eventStore, ex);
        }

        try
        {
            if (obligation is null)
            {
                await constraintIndexes.RebuildStaleIndexes(eventStore, previous, _persisted);
            }
            else
            {
                await RebuildOwedIndexes(eventStore, obligation, previous);
            }
        }
        catch (Exception ex)
        {
            logger.FailedStartingRebuildOfStaleIndexes(eventStore, ex);
        }

        return KernelRegistrationOutcome.Applied;
    }

    /// <summary>
    /// Replace the definitions in memory with the stored ones. A failure is logged only, so that the caller gets to see why the write failed.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the definitions belong to.</param>
    /// <returns>Awaitable task.</returns>
    async Task ReloadAfterFailedWrite(EventStoreName eventStore)
    {
        _mustReload = true;
        try
        {
            await ReloadIfRequired();
        }
        catch (Exception ex)
        {
            logger.FailedReloadingDefinitions(eventStore, ex);
        }
    }

    async Task ReloadIfRequired()
    {
        if (!_mustReload)
        {
            return;
        }

        await ReadStateAsync();
        SnapshotPersisted();
        _mustReload = false;
    }

    ConstraintReindexObligation? CreateObligation(
        IReadOnlyCollection<IConstraintDefinition> added,
        IReadOnlyCollection<IConstraintDefinition> changed,
        IReadOnlyCollection<IConstraintDefinition> previous)
    {
        var names = added.Concat(changed).OfType<UniqueConstraintDefinition>().Select(_ => _.Name).ToArray();
        return names.Length == 0
            ? null
            : new(
                ConstraintReindexObligationId.New(),
                names,
                [.. previous.OfType<UniqueConstraintDefinition>().Where(_ => names.Contains(_.Name))],
                [],
                (timeProvider ?? TimeProvider.System).GetUtcNow());
    }

    async Task RebuildOwedIndexes(EventStoreName eventStore, ConstraintReindexObligation obligation, IReadOnlyCollection<IConstraintDefinition> previous)
    {
        var coverage = await constraintIndexes.RebuildOwedIndexes(eventStore, previous, _persisted, obligation.Covered);
        var obligations = storage.GetEventStore(eventStore).ConstraintReindexObligations;
        if (coverage.IsComplete)
        {
            await obligations.Remove(obligation.Id);
            return;
        }

        logger.RebuildOfStaleIndexesIsOwed(eventStore, coverage.Shortfalls.Count, coverage.Shortfalls.First().Reason);
        await obligations.Save(obligation with { Covered = coverage.Covered });
    }

    async Task ConstraintsChanged(IReadOnlyCollection<ConstraintDefinitionChange> changes)
    {
        var channelId = ChannelId.Create(WellKnownBroadcastChannelNames.ConstraintsChanged, this.GetPrimaryKeyString());
        var channelWriter = _constraintsChangedChannel.GetChannelWriter<ConstraintsChanged>(channelId);
        await channelWriter.Publish(new ConstraintsChanged(changes));
    }

    /// <summary>
    /// Capture the definitions as they are persisted, and let their version be derived from them.
    /// </summary>
    /// <remarks>
    /// Reading the definitions and the version interleaves with a registration in progress, so an event sequence
    /// appending meanwhile is never blocked behind it - and a registration that refreshes those sequences is never
    /// blocked by them in turn. What they are served is therefore captured only once the definitions are persisted: a
    /// reader must never see a version whose definitions storage does not hold yet, or it would cache stale validators
    /// behind a current version.
    /// </remarks>
    void SnapshotPersisted()
    {
        _persisted = State.Constraints.ToArray();
        _version = null;
    }
}
