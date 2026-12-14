// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelConcepts;
extern alias KernelCore;

using System.Text.Json;
using Cratis.Chronicle.Storage;
using KernelConceptsNs = KernelConcepts::Cratis.Chronicle.Concepts;
using KernelEventSequences = KernelCore::Cratis.Chronicle.EventSequences;
using KernelScheduledAppends = KernelCore::Cratis.Chronicle.ScheduledAppends;

namespace Cratis.Chronicle.Testing.ScheduledAppends;

/// <summary>
/// Runs the real scheduled append policy without the grain's reminder and timer shell. A schedule that is due is delivered when it is
/// scheduled and whenever the scenario clock advances.
/// </summary>
internal sealed class InProcessScheduledAppends : KernelScheduledAppends::IScheduledAppends, IDisposable
{
    readonly SemaphoreSlim _turn = new(1);
    readonly KernelScheduledAppends::ScheduledAppendsDelivery _delivery;

    /// <summary>
    /// Initializes the scheduled appends of one namespace over its in-memory storage.
    /// </summary>
    /// <param name="storage">The scenario storage.</param>
    /// <param name="key">The serialized key of the grain: the event store and namespace.</param>
    /// <param name="json">The serializer options.</param>
    /// <param name="time">The scenario clock.</param>
    /// <param name="eventSequence">Resolves the event sequence an event is appended to.</param>
    internal InProcessScheduledAppends(IStorage storage, string key, JsonSerializerOptions json, ScenarioTime time, Func<KernelConceptsNs::EventSequences.EventSequenceId, KernelEventSequences::IEventSequence> eventSequence)
    {
        var parsed = JsonSerializer.Deserialize<StoreAndNamespace>(key)!;
        var store = storage.GetEventStore(new(parsed.EventStore));
        _delivery = new(
            store.GetNamespace(new(parsed.Namespace)).ScheduledAppends,
            store.EventTypes,
            new KernelCore::Cratis.Chronicle.EventTypes.EventTypeSchemaCache(storage),
            new(parsed.EventStore),
            json,
            new(),
            eventSequence,
            NullLogger<KernelScheduledAppends::ScheduledAppendsDelivery>.Instance,
            time);
    }

    /// <inheritdoc/>
    public Task<KernelScheduledAppends::ScheduleAppendResult> Schedule(
        string eventSequenceId,
        string key,
        DateTimeOffset due,
        KernelEventSequences::EventToAppend @event,
        IEnumerable<KernelConceptsNs::Auditing.Causation> causation,
        KernelConceptsNs::Identities.Identity causedBy,
        Cratis.Execution.CorrelationId correlationId) =>
        Turn(async () =>
        {
            var result = await _delivery.Schedule(eventSequenceId, key, due, @event, causation, causedBy, correlationId);
            await _delivery.Deliver();
            return result;
        });

    /// <inheritdoc/>
    public Task<KernelScheduledAppends::CancelScheduledAppendResult> Cancel(string eventSequenceId, string key) => Turn(() => _delivery.Cancel(eventSequenceId, key));

    /// <inheritdoc/>
    public Task Wake() => Turn(async () =>
    {
        await _delivery.Deliver();
        return true;
    });

    /// <inheritdoc/>
    public void Dispose() => _turn.Dispose();

    async Task<T> Turn<T>(Func<Task<T>> work)
    {
        await _turn.WaitAsync();
        try
        {
            return await work();
        }
        finally
        {
            _turn.Release();
        }
    }

    sealed record StoreAndNamespace(string EventStore, string Namespace);
}
