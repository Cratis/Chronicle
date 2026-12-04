// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Extensions.Logging;
using Orleans.Storage;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Represents an implementation of <see cref="IGrainStorage"/> for handling observer state storage.
/// </summary>
/// <param name="storage"><see cref="IStorage"/> for accessing underlying storage.</param>
/// <param name="logger">The logger.</param>
public class ObserverStateGrainStorageProvider(IStorage storage, ILogger<ObserverStateGrainStorageProvider> logger) : IGrainStorage
{
    readonly ObserverStateWriteMetrics? _metrics;

    /// <summary>
    /// The writer token each activation claimed, keyed by its grain state so a reload within the activation never claims again.
    /// </summary>
    readonly ConditionalWeakTable<object, WriterClaim> _writers = new();

    /// <summary>Initializes a provider that records snapshot saves.</summary>
    /// <param name="storage">The storage.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="metrics">The shared Chronicle metric set, if configured.</param>
    internal ObserverStateGrainStorageProvider(IStorage storage, ILogger<ObserverStateGrainStorageProvider> logger, MetricSet? metrics)
        : this(storage, logger) => _metrics = metrics is null ? null : new(metrics);

    /// <inheritdoc/>
    public Task ClearStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState) => Task.CompletedTask;

    /// <inheritdoc/>
    public async Task ReadStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState)
    {
        var actualGrainState = (grainState as IGrainState<ObserverState>)!;
        var observerKey = ObserverKey.Parse(grainId.Key.ToString()!);

        var eventStore = storage.GetEventStore(observerKey.EventStore);
        var eventStoreNamespace = eventStore.GetNamespace(observerKey.Namespace);
        var observers = eventStoreNamespace.Observers;
        var failedPartitionsStorage = eventStoreNamespace.FailedPartitions;
        var failedPartitions = await failedPartitionsStorage.GetFor(observerKey.ObserverId);
        var actualFailedPartitions = failedPartitions.Partitions.ToArray();
        var storedState = await observers.Get(observerKey.ObserverId);
        try
        {
            await eventStore.EnsureObserverCompatibility(observerKey.ObserverId, storedState);
        }
        catch (ObserverKernelBelowDowngradeFloor exception)
        {
            logger.KernelBelowDowngradeFloor(exception, observerKey);
            throw;
        }

        var recordExists = IsStoredRecord(storedState);
        actualGrainState.RecordExists = recordExists;

        // Only the first read of an activation claims: a reload must neither fence the activation out nor adopt a newer writer's token.
        if (!_writers.TryGetValue(grainState, out _))
        {
            var token = await observers.ClaimWriter(observerKey.ObserverId, observerKey.EventSequenceId);
            _writers.AddOrUpdate(grainState, new WriterClaim { Token = token });
        }

        // The observer mutates its partition sets in place, so it must own them - never share them with the storage
        // or with another observer's state.
        actualGrainState.State = storedState with
        {
            // Preserve a missing record's sentinel until the observer activation supplies its identity.
            Identifier = recordExists ? observerKey.ObserverId : ObserverId.Unspecified,
            ReplayingPartitions = new HashSet<Key>(storedState.ReplayingPartitions),
            CatchingUpPartitions = new HashSet<Key>(storedState.CatchingUpPartitions),
            InFlightPartitions = new HashSet<Key>(storedState.InFlightPartitions),
            FailedPartitions = actualFailedPartitions,
            FailedPartitionCount = actualFailedPartitions.Length
        };
    }

    /// <inheritdoc/>
    public virtual async Task WriteStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState)
    {
        var actualGrainState = (grainState as IGrainState<ObserverState>)!;
        var observerKey = ObserverKey.Parse(grainId.Key.ToString()!);

        var observers = storage.GetEventStore(observerKey.EventStore).GetNamespace(observerKey.Namespace).Observers;
        var claim = _writers.GetValue(grainState, _ => new WriterClaim());
        if (!await observers.Save(actualGrainState.State!, observerKey.EventSequenceId, claim.Token))
        {
            var stored = await observers.Get(observerKey.ObserverId);
            throw new ObserverKeyDoesNotMatchDefinition(observerKey, stored.Owner ?? Concepts.EventSequences.EventSequenceId.Unspecified);
        }

        // The record did not exist when this activation read, so nothing could be claimed; claim now that the first save created it.
        if (claim.Token == ObserverWriterToken.None)
        {
            claim.Token = await observers.ClaimWriter(observerKey.ObserverId, observerKey.EventSequenceId);
        }

        _metrics?.RecordSave();
    }

    /// <summary>
    /// Gets whether the stored state is an actual record, rather than the empty state the storage reports
    /// when no record exists.
    /// </summary>
    /// <param name="state">The state as reported by the storage.</param>
    /// <returns>True when the state carries anything a stored record carries; false when it is empty.</returns>
    /// <remarks>
    /// <see cref="ObserverState.Empty"/> is a per-access factory and the record's synthesized equality compares
    /// the partition sets by reference, so emptiness is recognized field by field rather than by equality
    /// against a fresh empty state.
    /// </remarks>
    static bool IsStoredRecord(ObserverState state) =>
        state.Identifier != ObserverId.Unspecified
        || state.LastHandledEventSequenceNumber.IsActualValue
        || state.RunningState != ObserverRunningState.Unknown
        || state.FailedPartitionCount != FailedPartitionCount.Zero
        || state.IsReplaying
        || state.SubscribesToAllEvents
        || state.ReplayingPartitions.Count > 0
        || state.CatchingUpPartitions.Count > 0
        || state.InFlightPartitions.Count > 0;

    sealed class WriterClaim
    {
        public ObserverWriterToken Token { get; set; } = ObserverWriterToken.None;
    }
}
