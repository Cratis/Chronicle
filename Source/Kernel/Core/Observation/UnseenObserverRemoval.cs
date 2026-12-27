// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics.OpenTelemetry.Tracing;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage;
using Cratis.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Removes client reactors and reducers that no client has held a subscription to for
/// <see cref="Observers.UnseenRemovalAfter"/>, as decided in decision 0035.
/// </summary>
/// <remarks>
/// The sweep reads storage, not grains: it lists the client-owned definitions of an event store, reads the recorded
/// last-seen time of each batch of them in every namespace, and only activates an observer that is a candidate. An
/// observer with no recorded time never is: reading it records the current time, which starts its clock. The removal
/// uses <see cref="IObserverRemover.RemoveUnseen"/>, which keeps the reducer definition and applies the same
/// removal guards as an explicit request. Every silo runs the sweep; it is idempotent, so concurrent sweeps need
/// no coordination.
/// </remarks>
/// <param name="storage"><see cref="IStorage"/> for reading definitions and last-seen times.</param>
/// <param name="grainFactory"><see cref="IGrainFactory"/> for the guards that need an observer's live state.</param>
/// <param name="remover">The <see cref="IObserverRemover"/> that removes the observer records.</param>
/// <param name="options">The <see cref="ChronicleOptions"/>.</param>
/// <param name="logger">The <see cref="ILogger{T}"/>.</param>
/// <param name="meter">The Chronicle <see cref="IMeter{T}"/>.</param>
/// <param name="timeProvider">The optional <see cref="TimeProvider"/>.</param>
/// <param name="durableSubscriptionRecords">The optional <see cref="IDurableSubscriptionRecords"/>; a record is read once per pass, and an observer released while dormant is seen only when a client the record names is connected.</param>
public sealed class UnseenObserverRemoval(
    IStorage storage,
    IGrainFactory grainFactory,
    IObserverRemover remover,
    IOptions<ChronicleOptions> options,
    ILogger<UnseenObserverRemoval> logger,
    [FromKeyedServices(WellKnown.MeterName)] IMeter<UnseenObserverRemoval> meter,
    TimeProvider? timeProvider = null,
    IDurableSubscriptionRecords? durableSubscriptionRecords = null) : ILifecycleParticipant<ISiloLifecycle>, IDisposable
{
    const int DefaultBatchSize = 100;
    static readonly TimeSpan _defaultSweepInterval = TimeSpan.FromHours(1);

    readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    readonly Counter<long>? _removed = meter.ActualMeter?.CreateCounter<long>(
        "chronicle.observers.unseen_removed",
        "{observer}",
        "Client observers removed because no client had subscribed to them for the configured period");
    readonly Counter<long>? _staleRecords = meter.ActualMeter?.CreateCounter<long>(
        "chronicle.observers.unseen_stale_durable_subscriptions",
        "{observer}",
        "Durable subscriptions found naming no connected client by the unseen-observer sweep");
    readonly ConcurrentDictionary<(EventStoreName EventStore, ObserverId ObserverId), byte> _removing = new();
    CancellationTokenSource? _cancellation;
    Task _loop = Task.CompletedTask;

    enum Removability
    {
        Removable = 0,
        Kept = 1,
        Repairing = 2
    }

    enum RecordVerdict
    {
        None = 0,
        Held = 1,
        Stale = 2,
        Defer = 3
    }

    /// <inheritdoc/>
    public void Dispose() => _cancellation?.Dispose();

    /// <inheritdoc/>
    public void Participate(ISiloLifecycle lifecycle) =>
        lifecycle.Subscribe(nameof(UnseenObserverRemoval), ServiceLifecycleStage.Active, Start, Stop);

    /// <summary>
    /// Runs one sweep over every event store.
    /// </summary>
    /// <returns>The number of observers removed.</returns>
    public async Task<int> Sweep()
    {
        var settings = options.Value.Observers;
        if (!settings.UnseenRemovalEnabled)
        {
            return 0;
        }

        var removed = 0;
        foreach (var eventStore in await storage.GetEventStores())
        {
            try
            {
                removed += await Sweep(eventStore, settings);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.SweepFailed(eventStore, ex);
            }
        }

        return removed;
    }

    static async Task<RecordVerdict> VerdictFor(SweepPass pass, Storage.Observation.ObserverDurableSubscription record)
    {
        // A kernel-served record names no client to check, and a client kind that names none holds nothing.
        if (!record.Kind.IsServedByClient() || record.Targets.Count == 0)
        {
            return RecordVerdict.None;
        }

        return await pass.Presence.Of(record) switch
        {
            NamedClientsState.Connected => RecordVerdict.Held,
            NamedClientsState.Absent => RecordVerdict.Stale,
            _ => RecordVerdict.Defer
        };
    }

    async Task<int> Sweep(EventStoreName eventStore, Observers settings)
    {
        var eventStoreStorage = storage.GetEventStore(eventStore);
        var candidates = (await eventStoreStorage.Observers.GetAll())
            .Where(definition => definition.Owner == ObserverOwner.Client && definition.Type is ObserverType.Reactor or ObserverType.Reducer)
            .ToArray();
        if (candidates.Length == 0)
        {
            return 0;
        }

        var namespaces = (await eventStoreStorage.Namespaces.GetAll()).Select(@namespace => @namespace.Name).ToArray();
        var batchSize = settings.UnseenRemovalBatchSize < 1 ? DefaultBatchSize : settings.UnseenRemovalBatchSize;
        var now = _time.GetUtcNow();
        var period = settings.UnseenRemovalAfter > TimeSpan.Zero ? settings.UnseenRemovalAfter : Observers.DefaultUnseenRemovalAfter;
        var cutoff = now - period;
        var removed = 0;
        var pass = new SweepPass(eventStore, now, cutoff, new NamedClientPresence(grainFactory), []);

        foreach (var batch in candidates.Chunk(batchSize))
        {
            var ids = batch.Select(definition => definition.Identifier).ToArray();
            var lastSeen = new Dictionary<EventStoreNamespaceName, IReadOnlyDictionary<ObserverId, DateTimeOffset>>();
            foreach (var @namespace in namespaces)
            {
                lastSeen[@namespace] = await eventStoreStorage.GetNamespace(@namespace).Observers.GetLastSeenAt(ids, now);
            }

            foreach (var definition in batch)
            {
                var withState = namespaces.Where(@namespace => lastSeen[@namespace].ContainsKey(definition.Identifier)).ToArray();

                // Without any state record there is nowhere to hold a clock, so there is nothing to time out.
                if (withState.Length == 0 || withState.Any(@namespace => lastSeen[@namespace][definition.Identifier] > cutoff))
                {
                    continue;
                }

                try
                {
                    if (await Remove(pass, definition, withState))
                    {
                        removed++;
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.RemovalFailed(eventStore, definition.Identifier, ex);
                }
            }
        }

        return removed;
    }

    async Task<bool> Remove(SweepPass pass, Storage.Observation.ObserverDefinition definition, EventStoreNamespaceName[] namespaces)
    {
        // Two sweeps on a silo can reach the same candidate at the same time. The one that got there first removes it; the other leaves
        // it alone, so the removal is reported, logged and counted once. Sweeps on different silos are not coordinated by this.
        var key = (pass.EventStore, definition.Identifier);
        if (!_removing.TryAdd(key, 0))
        {
            return false;
        }

        try
        {
            return await RemoveWhenRemovable(pass, definition, namespaces);
        }
        finally
        {
            _removing.TryRemove(key, out _);
        }
    }

    async Task<bool> RemoveWhenRemovable(SweepPass pass, Storage.Observation.ObserverDefinition definition, EventStoreNamespaceName[] namespaces)
    {
        var eventStore = pass.EventStore;
        var removable = true;
        foreach (var @namespace in namespaces)
        {
            var removability = await IsRemovableIn(pass, @namespace, definition);
            if (removability == Removability.Removable)
            {
                continue;
            }

            // A namespace that is being repaired does not stop the pass: the others are asked too, so a stale record in each of them
            // is repaired in this period rather than one period after the other. Any other reason to keep it ends the pass.
            if (removability == Removability.Kept)
            {
                return false;
            }

            removable = false;
        }

        if (!removable)
        {
            return false;
        }

        // The snapshot is as old as the batch. An observer that was seen meanwhile has a fresh time, which wins.
        foreach (var @namespace in namespaces)
        {
            var current = await storage.GetEventStore(eventStore).GetNamespace(@namespace).Observers.GetLastSeenAt([definition.Identifier], pass.Now);
            if (current.TryGetValue(definition.Identifier, out var seenAt) && seenAt > pass.Cutoff)
            {
                return false;
            }
        }

        var result = await remover.RemoveUnseen(eventStore, definition.Identifier, definition.EventSequenceId);
        if (result.Outcome != ObserverRemovalOutcome.Removed)
        {
            return false;
        }

        foreach (var @namespace in namespaces)
        {
            logger.RemovedUnseenObserver(eventStore, @namespace, definition.Identifier);
        }

        _removed?.Add(1);
        return true;
    }

    async Task<Removability> IsRemovableIn(SweepPass pass, EventStoreNamespaceName @namespace, Storage.Observation.ObserverDefinition definition)
    {
        var eventStore = pass.EventStore;
        var now = pass.Now;
        var observerKey = new ObserverKey(definition.Identifier, eventStore, @namespace, definition.EventSequenceId);
        var observer = grainFactory.GetGrain<IObserver>(observerKey);
        var namespaceStorage = storage.GetEventStore(eventStore).GetNamespace(@namespace);

        // A durable record is not proof that a client is alive: the sweep checks the clients it names itself, and does not wake
        // an observer whose record is up to date. A record that names no connected client is stale; its observer is asked to
        // repair it (it records the time itself once that is confirmed), and the sweep removes nothing in this pass.
        switch (await RecordOf(pass, observerKey))
        {
            case RecordVerdict.Held:
                await namespaceStorage.Observers.SaveLastSeenAt(definition.Identifier, now, definition.EventSequenceId);
                return Removability.Kept;
            case RecordVerdict.Stale:
                _staleRecords?.Add(1);
                logger.StaleDurableSubscriptionFound(eventStore, @namespace, definition.Identifier);
                await observer.CheckHealth();
                return Removability.Repairing;
            case RecordVerdict.Defer:
                logger.UnseenObserverDeferred(eventStore, @namespace, definition.Identifier);
                return Removability.Kept;
        }

        if (await observer.IsSubscribed())
        {
            // Seen right now: an observer subscribed through a node that does not record it must not be asked about every sweep.
            await namespaceStorage.Observers.SaveLastSeenAt(definition.Identifier, now, definition.EventSequenceId);
            return Removability.Kept;
        }

        if ((await observer.GetState()).RunningState != ObserverRunningState.Disconnected)
        {
            return Removability.Kept;
        }

        if ((await namespaceStorage.FailedPartitions.GetFor(definition.Identifier)).Partitions.Any())
        {
            return Removability.Kept;
        }

        var jobs = await grainFactory.GetJobsManager(eventStore, @namespace).GetUnfinishedJobs();
        return jobs.Any(job => job.Request is IObserverJobRequest request && request.ObserverKey.ObserverId == definition.Identifier)
            ? Removability.Kept
            : Removability.Removable;
    }

    async Task<RecordVerdict> RecordOf(SweepPass pass, ObserverKey observerKey)
    {
        if (durableSubscriptionRecords?.CanBeRelied != true)
        {
            return RecordVerdict.None;
        }

        IReadOnlyDictionary<ObserverId, Storage.Observation.ObserverDurableSubscription> records;
        try
        {
            records = await ReadRecords(pass, observerKey);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.UnseenObserverDeferred(observerKey.EventStore, observerKey.Namespace, observerKey.ObserverId, ex);
            return RecordVerdict.Defer;
        }

        return records.TryGetValue(observerKey.ObserverId, out var record)
            ? await VerdictFor(pass, record)
            : RecordVerdict.None;
    }

    Task<IReadOnlyDictionary<ObserverId, Storage.Observation.ObserverDurableSubscription>> ReadRecords(SweepPass pass, ObserverKey observerKey)
    {
        var key = (observerKey.Namespace, observerKey.EventSequenceId);
        if (!pass.Reads.TryGetValue(key, out var read))
        {
            read = ReadFresh(pass.EventStore, observerKey);
            pass.Reads[key] = read;
        }

        return read;
    }

    async Task<IReadOnlyDictionary<ObserverId, Storage.Observation.ObserverDurableSubscription>> ReadFresh(EventStoreName eventStore, ObserverKey observerKey) =>
        await durableSubscriptionRecords!.GetAll(eventStore, observerKey.Namespace, observerKey.EventSequenceId, fresh: true);

    Task Start(CancellationToken cancellationToken)
    {
        _cancellation = new();
        _loop = DetachedExecution.Run(() => Loop(_cancellation.Token));
        return Task.CompletedTask;
    }

    async Task Stop(CancellationToken cancellationToken)
    {
        if (_cancellation is null) return;
        await _cancellation.CancelAsync();
        try
        {
            await _loop.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Stopping: the sweep is abandoned and runs again on the next start.
        }
    }

    async Task Loop(CancellationToken cancellationToken)
    {
        try
        {
            var interval = options.Value.Observers.UnseenRemovalSweepInterval;
            if (interval <= TimeSpan.Zero)
            {
                interval = _defaultSweepInterval;
            }

            // Spread the silos so that two of them rarely sweep at the same moment.
            await Task.Delay(TimeSpan.FromTicks((long)(interval.Ticks * 0.1 * Random.Shared.NextDouble())), _time, cancellationToken);

            using var timer = new PeriodicTimer(interval, _time);
            do
            {
                try
                {
                    await Sweep();
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.SweepFailed(string.Empty, ex);
                }
            }
            while (await timer.WaitForNextTickAsync(cancellationToken));
        }
        catch (OperationCanceledException)
        {
            // Stopping.
        }
    }

    sealed record SweepPass(
        EventStoreName EventStore,
        DateTimeOffset Now,
        DateTimeOffset Cutoff,
        NamedClientPresence Presence,
        Dictionary<(EventStoreNamespaceName Namespace, EventSequenceId Sequence), Task<IReadOnlyDictionary<ObserverId, Storage.Observation.ObserverDurableSubscription>>> Reads);
}
