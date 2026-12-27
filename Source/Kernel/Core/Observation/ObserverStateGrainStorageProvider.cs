// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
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
        var versioned = await observers.GetVersioned(observerKey.ObserverId);
        var storedState = versioned.State;
        try
        {
            await eventStore.EnsureObserverCompatibility(observerKey.ObserverId, storedState);
        }
        catch (ObserverKernelBelowDowngradeFloor exception)
        {
            logger.KernelBelowDowngradeFloor(exception, observerKey);
            throw;
        }

        var recordExists = versioned.Revision != ObserverStateRevision.Absent;
        actualGrainState.RecordExists = recordExists;
        actualGrainState.ETag = versioned.Revision.ToETag();

        // The observer mutates its partition sets in place, so it must own them - never share them with the storage
        // or with another observer's state.
        actualGrainState.State = storedState with
        {
            // Preserve a missing record's sentinel until the observer activation supplies its identity.
            Identifier = recordExists ? observerKey.ObserverId : ObserverId.Unspecified,
            ReplayingPartitions = new HashSet<Key>(storedState.ReplayingPartitions),
            CatchingUpPartitions = new HashSet<Key>(storedState.CatchingUpPartitions),
            InFlightPartitions = new HashSet<Key>(storedState.InFlightPartitions),
            HeldBackDeliveries = storedState.HeldBackDeliveries?.ToArray(),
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
        var result = await observers.Save(AsStored(actualGrainState.State!), observerKey.EventSequenceId, ObserverStateRevision.FromETag(grainState.ETag));
        if (result.Outcome == ObserverStateSaveOutcome.OwnedByAnotherSequence)
        {
            var stored = await observers.Get(observerKey.ObserverId);
            throw new ObserverKeyDoesNotMatchDefinition(observerKey, stored.Owner ?? EventSequenceId.Unspecified);
        }

        if (result.Outcome == ObserverStateSaveOutcome.RevisionConflict)
        {
            throw new InconsistentStateException(
                $"Observer state for '{observerKey}' changed since it was read",
                await ReadStoredETag(observers, observerKey.ObserverId),
                grainState.ETag);
        }

        actualGrainState.ETag = result.Revision!.ToETag();
        actualGrainState.RecordExists = true;
        _metrics?.RecordSave();
    }

    /// <summary>
    /// Gets the state as it is stored: its next position never passes an event a live page has not settled yet.
    /// </summary>
    /// <param name="state">The state held in memory.</param>
    /// <returns>The state to store.</returns>
    internal static ObserverState AsStored(ObserverState state) => state.PageWriteLimit is { } limit
        ? state with { NextEventSequenceNumber = limit < state.NextEventSequenceNumber ? limit : state.NextEventSequenceNumber, PageWriteLimit = null }
        : state;

    static async Task<string?> ReadStoredETag(IObserverStateStorage observers, ObserverId observerId)
    {
        try
        {
            return (await observers.GetVersioned(observerId)).Revision.ToETag();
        }
        catch (Exception)
        {
            // The ETag is diagnostic only. The conflict must not be masked by a read failure.
            return null;
        }
    }
}
