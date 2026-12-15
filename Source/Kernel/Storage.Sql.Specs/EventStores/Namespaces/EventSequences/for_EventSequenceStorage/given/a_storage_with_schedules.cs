// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.ScheduledAppends;
using Cratis.Chronicle.Storage.Sql.EventStores.ScheduledAppends;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.given;

public class a_storage_with_schedules : an_event_sequence_storage
{
    protected static readonly DateTimeOffset _due = DateTimeOffset.UnixEpoch.AddDays(100);
    protected ScheduledAppendsStorage<EventSequenceDbContext> _schedules;

    void Establish()
    {
        // The fixture provisions only the event table; the schedule table is created from the model, whichever provider the specs run on.
        using (var context = CreateContext())
        {
            var statements = context.Database.GenerateCreateScript()
                .Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Where(statement => statement.Contains("ScheduledAppends", StringComparison.Ordinal));
            foreach (var statement in statements)
            {
                context.Database.ExecuteSqlRaw(statement);
            }
        }

        _schedules = new(() => _database.EventSequenceTable(_eventStore, _namespace, _eventSequenceId));
    }

    protected ScheduledAppend Schedule(string key, string fingerprint = "one") =>
        new(_eventSequenceId.Value, key, 0, "some-source", "some-event-type+1", _due, "{\"event\":1}", fingerprint, ScheduledAppendState.Pending, _due.AddDays(-1));

    protected EventToAppendToStorage EventAt(ulong sequenceNumber) => new(
        sequenceNumber,
        EventSourceType.Default,
        "some-source",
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
}
