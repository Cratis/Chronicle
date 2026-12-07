// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Sequences;
using Cratis.Chronicle.Setup;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging;
using Orleans.Storage;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Represents an implementation of <see cref="IGrainStorage"/> for handling event sequence state storage.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="EventSequencesStorageProvider"/> class.
/// </remarks>
/// <param name="storage"><see cref="IStorage"/> for accessing storage for the cluster.</param>
/// <param name="reservedEventSequenceIds">The active provider's reserved sequence names.</param>
/// <param name="namespaceIncarnations">The opt-in namespace lifecycle admission.</param>
/// <param name="logger">The <see cref="ILogger{T}"/> for reporting refused writes.</param>
/// <param name="timeProvider">The optional <see cref="TimeProvider"/> bounding a fenced write.</param>
public class EventSequencesStorageProvider(
    IStorage storage,
    IReservedEventSequenceIds reservedEventSequenceIds,
    INamespaceIncarnations namespaceIncarnations,
    ILogger<EventSequencesStorageProvider> logger,
    TimeProvider? timeProvider = null) : IGrainStorage, IOwnWriteRetries
{
    static readonly TimeSpan _fencedWriteBudget = TimeSpan.FromSeconds(10);

    readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <inheritdoc/>
    public Task ClearStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState) => Task.CompletedTask;

    /// <inheritdoc/>
    /// <remarks>
    /// The persisted state is only a warm-start snapshot — the event sequence no longer writes it on every append.
    /// The authoritative source is the event tail: <see cref="EventSequenceState.SequenceNumber"/> is always rebuilt
    /// from the actual tail here, and the per-event-type tails are rebuilt from the events whenever the persisted
    /// snapshot is stale (a crash lost appends since the last periodic write) or missing, so no sequence-number
    /// correctness is lost between periodic writes.
    /// </remarks>
    public async Task ReadStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState)
    {
        var actualGrainState = (grainState as IGrainState<EventSequenceState>)!;
        var key = EventSequenceKey.Parse(grainId.Key.ToString()!);
        var activationIncarnation = await CaptureActivationIncarnation(key);
        if (ReservedEventSequenceRules.MayBeReserved(reservedEventSequenceIds, key.EventStore, key.Namespace, key.EventSequenceId))
        {
            actualGrainState.State = new EventSequenceState { ActivationIncarnation = activationIncarnation };
            return;
        }

        var eventTypesStorage = storage.GetEventStore(key.EventStore).EventTypes;
        var eventSequenceStorage = storage.GetEventStore(key.EventStore).GetNamespace(key.Namespace).GetEventSequence(key.EventSequenceId);
        actualGrainState.State = await eventSequenceStorage.GetState();
        actualGrainState.State.ActivationIncarnation = activationIncarnation;
        var persistedSequenceNumber = actualGrainState.State.SequenceNumber;
        await SetNextSequenceNumberFromActualTail(eventSequenceStorage, actualGrainState);
        await RebuildTailSequenceNumbersForEventTypesIfStale(eventTypesStorage, eventSequenceStorage, actualGrainState, persistedSequenceNumber);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The state an activation holds was derived in the namespace incarnation it activated in. Once that namespace has
    /// been removed and created again, a write from the retired activation would put the old incarnation's sequence
    /// number, tails and mutation epoch into the new one. The write is therefore fenced on the namespace marker in the
    /// same transaction, and a refusal is a <see cref="NamespaceCommitRejected"/> the caller decides about.
    /// </remarks>
    /// <exception cref="NamespaceCommitRejected">The namespace is no longer the incarnation the activation was loaded in.</exception>
    public async Task WriteStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState)
    {
        var key = EventSequenceKey.Parse(grainId.Key.ToString()!);
        var eventSequenceState = (grainState.State as EventSequenceState)!;
        var eventSequenceStorage = storage.GetEventStore(key.EventStore).GetNamespace(key.Namespace).GetEventSequence(key.EventSequenceId);
        if (!namespaceIncarnations.Enabled || eventSequenceStorage is not INamespaceFencedEventSequenceStorage fenced)
        {
            await eventSequenceStorage.SaveState(eventSequenceState);
            return;
        }

        var incarnation = eventSequenceState.ActivationIncarnation ?? await AdoptFirstIncarnation(key, eventSequenceState);
        await fenced.SaveState(FenceFor(incarnation), eventSequenceState);
    }

    /// <inheritdoc/>
    public bool OwnsWriteRetries(GrainId grainId)
    {
        if (!namespaceIncarnations.Enabled) return false;
        var key = EventSequenceKey.Parse(grainId.Key.ToString());
        return storage.GetEventStore(key.EventStore).GetNamespace(key.Namespace).GetEventSequence(key.EventSequenceId) is INamespaceFencedEventSequenceStorage;
    }

    NamespaceCommitContext FenceFor(NamespaceIncarnationId incarnation) =>
        new(incarnation, CancellationToken.None)
        {
            ActivationIncarnation = incarnation,
            Deadline = _timeProvider.GetUtcNow() + _fencedWriteBudget
        };

    /// <summary>
    /// An activation without an incarnation was loaded before its namespace had a lifecycle. It may only carry on when the
    /// namespace is still the first, open incarnation: lifecycles are never deleted and a recreation always names the
    /// incarnation it replaced, so this proves the namespace was never dropped since the activation loaded. The fenced
    /// save then asserts the marker atomically. Anything else fails closed - nothing is adopted and nothing is saved.
    /// </summary>
    /// <param name="key">The <see cref="EventSequenceKey"/> of the activation.</param>
    /// <param name="state">The activation's <see cref="EventSequenceState"/>, which receives the adopted incarnation.</param>
    /// <returns>The adopted <see cref="NamespaceIncarnationId"/>.</returns>
    /// <exception cref="NamespaceCommitRejected">The namespace is not the first open incarnation.</exception>
    async Task<NamespaceIncarnationId> AdoptFirstIncarnation(EventSequenceKey key, EventSequenceState state)
    {
        var lifecycle = await namespaceIncarnations.GetStorage(key.EventStore).NamespaceLifecycles.Get(key.Namespace);
        if (lifecycle is not { Status: NamespaceLifecycleStatus.Open, PreviousIncarnation: null } ||
            !string.Equals(lifecycle.Namespace.Value, key.Namespace.Value, StringComparison.Ordinal))
        {
            logger.RefusedStateWriteWithoutIncarnation(key.EventSequenceId, key.EventStore, key.Namespace, lifecycle?.Status.ToString() ?? "NoLifecycle");
            throw new NamespaceCommitRejected(NamespaceCommitRejectionReason.IncarnationMismatch);
        }

        state.ActivationIncarnation = lifecycle.Incarnation;
        return lifecycle.Incarnation;
    }

    async Task<NamespaceIncarnationId?> CaptureActivationIncarnation(EventSequenceKey key)
    {
        if (!namespaceIncarnations.Enabled) return null;
        var lifecycle = await namespaceIncarnations.GetStorage(key.EventStore).NamespaceLifecycles.Get(key.Namespace);
        return lifecycle?.Status switch
        {
            null => null,
            NamespaceLifecycleStatus.Open => lifecycle.Incarnation,
            NamespaceLifecycleStatus.RecoveryRequired => throw new NamespaceRecoveryRequired(key.Namespace),
            _ => throw new NamespaceClosing(key.Namespace)
        };
    }

    async Task RebuildTailSequenceNumbersForEventTypesIfStale(
        IEventTypesStorage eventTypesStorage,
        IEventSequenceStorage eventSequenceStorage,
        IGrainState<EventSequenceState> actualGrainState,
        EventSequenceNumber persistedSequenceNumber)
    {
        var state = actualGrainState.State!;
        if (state.SequenceNumber <= EventSequenceNumber.First)
        {
            return;
        }

        // The persisted per-event-type tails are only trustworthy when the snapshot was written at the current tail —
        // a clean deactivation or the most recent periodic write. If the actual tail has moved past the persisted
        // sequence number, appends were lost to a crash between periodic writes, so the tails are rebuilt from the events.
        var snapshotIsCurrent = state.TailSequenceNumberPerEventType.Count > 0 && persistedSequenceNumber == state.SequenceNumber;
        if (snapshotIsCurrent)
        {
            return;
        }

        var eventSchemas = await eventTypesStorage.GetLatestForAllEventTypes();
        var eventTypes = eventSchemas.Select(_ => _.Type).ToArray();
        var sequenceNumbers = await eventSequenceStorage.GetTailSequenceNumbersForEventTypes(eventTypes);
        state.TailSequenceNumberPerEventType = sequenceNumbers
                                                    .Where(_ => _.Value != EventSequenceNumber.Unavailable)
                                                    .ToDictionary(_ => _.Key.Id, _ => _.Value);
    }

    async Task SetNextSequenceNumberFromActualTail(IEventSequenceStorage eventSequenceStorage, IGrainState<EventSequenceState> actualGrainState)
    {
        var tailSequenceNumber = await eventSequenceStorage.GetTailSequenceNumber();
        actualGrainState.State!.SequenceNumber = tailSequenceNumber == EventSequenceNumber.Unavailable
            ? EventSequenceNumber.First
            : tailSequenceNumber.Next();
    }
}
