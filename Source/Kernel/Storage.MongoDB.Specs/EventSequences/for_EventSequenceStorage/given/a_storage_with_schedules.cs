// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.given;

public abstract class a_storage_with_schedules(ReplicaSetMongoDBFixture fixture) : a_replica_set_event_sequence_storage(fixture)
{
    protected static readonly DateTimeOffset _due = DateTimeOffset.UnixEpoch.AddDays(100);

    protected static ScheduledAppend Schedule(string key, string fingerprint = "one") =>
        new("event-log", key, 0, "some-source", "some-event+1", _due, "{\"event\":1}", fingerprint, ScheduledAppendState.Pending, _due.AddDays(-1));
}
