// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.ScheduledAppends;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.Sequences;

/// <summary>
/// The state of a scheduled append.
/// </summary>
/// <param name="EventSequenceId">The event sequence the event is appended to.</param>
/// <param name="Key">The key of the schedule.</param>
/// <param name="Revision">The revision of the key.</param>
/// <param name="EventSourceId">The event source the event is appended to.</param>
/// <param name="EventType">The event type, as its identifier and generation.</param>
/// <param name="Due">When the event is due to be appended.</param>
/// <param name="State">The state.</param>
/// <param name="ScheduledAt">When this revision was scheduled.</param>
/// <param name="Attempts">The deliveries that were refused.</param>
/// <param name="NextAttempt">When delivery is tried next, while it is pending.</param>
/// <param name="EndedAt">When it was delivered, cancelled or failed.</param>
/// <param name="SequenceNumber">The sequence number the event got, once delivered.</param>
/// <param name="LastError">The most recent refusal.</param>
[ReadModel]
[BelongsTo(WellKnownServices.EventSequences)]
public record ScheduledAppendSnapshot(
    string EventSequenceId,
    string Key,
    long Revision,
    string EventSourceId,
    string EventType,
    DateTimeOffset Due,
    ScheduledAppendState State,
    DateTimeOffset ScheduledAt,
    int Attempts,
    DateTimeOffset? NextAttempt,
    DateTimeOffset? EndedAt,
    ulong? SequenceNumber,
    string? LastError)
{
    const int DefaultLimit = 100;
    const int MaxLimit = 1000;

    /// <summary>
    /// Gets one scheduled append.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <param name="eventSequenceId">The event sequence.</param>
    /// <param name="key">The key of the schedule.</param>
    /// <param name="storage">The kernel storage.</param>
    /// <returns>The scheduled append, or null when there is none.</returns>
    public static async Task<ScheduledAppendSnapshot?> GetScheduledAppend(
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        Concepts.EventSequences.EventSequenceId eventSequenceId,
        string key,
        IStorage storage)
    {
        var schedule = await Schedules(storage, eventStore, @namespace).Get(eventSequenceId.Value, key);
        return schedule is null ? null : ScheduledAppendSnapshotConverters.From(schedule);
    }

    /// <summary>
    /// Gets the scheduled appends of an event sequence, earliest due first.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <param name="eventSequenceId">The event sequence.</param>
    /// <param name="storage">The kernel storage.</param>
    /// <param name="eventSourceId">Only the schedules of this event source, or all when not given.</param>
    /// <param name="state">Only the schedules in this state, or all when any.</param>
    /// <param name="limit">The most schedules to return. Defaults to 100.</param>
    /// <returns>The scheduled appends.</returns>
    public static async Task<IEnumerable<ScheduledAppendSnapshot>> GetScheduledAppends(
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        Concepts.EventSequences.EventSequenceId eventSequenceId,
        IStorage storage,
        string? eventSourceId = default,
        ScheduledAppendStateFilter state = ScheduledAppendStateFilter.Any,
        int? limit = default)
    {
        var take = Math.Clamp(limit ?? DefaultLimit, 1, MaxLimit);
        var schedules = await Schedules(storage, eventStore, @namespace).GetMany(eventSequenceId.Value, eventSourceId, state.ToStorage(), take);
        return schedules.Select(ScheduledAppendSnapshotConverters.From).ToArray();
    }

    static IScheduledAppendsStorage Schedules(IStorage storage, EventStoreName eventStore, EventStoreNamespaceName @namespace) =>
        storage.GetEventStore(eventStore).GetNamespace(@namespace).ScheduledAppends;
}
