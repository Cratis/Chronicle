// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.InMemory.Identities;
using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.Storage.InMemory.EventSequences.for_EventSequenceStorage.given;

public class a_storage_with_scheduled_appends : Specification
{
    protected static readonly EventType _eventType = new("some-event-type", EventTypeGeneration.First);
    protected static readonly DateTimeOffset _due = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
    protected ScheduledAppends.ScheduledAppendsStorage _schedules;
    protected EventSequenceStorage _storage;

    void Establish()
    {
        _schedules = new();
        _storage = new("SomeEventStore", EventStoreNamespaceName.Default, EventSequenceId.Log, new IdentityStorage(), null, _schedules);
    }

    protected static EventToAppendToStorage EventAt(EventSequenceNumber sequenceNumber) => new(
        sequenceNumber,
        EventSourceType.Default,
        "source",
        EventStreamType.All,
        EventStreamId.Default,
        _eventType,
        CorrelationId.New(),
        [],
        [],
        [],
        DateTimeOffset.UtcNow,
        new ExpandoObject(),
        EventHash.NotSet);

    protected static ScheduledAppend Schedule(string key, string fingerprint = "one") => new(
        EventSequenceId.Log.Value,
        key,
        0,
        "source",
        "some-event-type",
        _due,
        "{}",
        fingerprint,
        ScheduledAppendState.Pending,
        DateTimeOffset.UtcNow);
}
