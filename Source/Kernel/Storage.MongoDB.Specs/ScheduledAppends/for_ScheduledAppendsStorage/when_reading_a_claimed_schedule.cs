// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.Storage.MongoDB.ScheduledAppends.for_ScheduledAppendsStorage;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_reading_a_claimed_schedule(ReplicaSetMongoDBFixture fixture) : given.a_scheduled_appends_storage(fixture)
{
    ScheduledAppend _scheduled;
    ScheduledAppend _stored;

    async Task Because()
    {
        var storage = NewStorage();
        _scheduled = Schedule() with { ScheduledAt = _now.AddTicks(1), Payload = "{ \"b\": 1.0, \"a\": \"\u00e6\" }" };
        await storage.Schedule(_scheduled);
        await storage.TryClaim((await storage.Get("log", "trial:1"))!, _now, _now.AddMinutes(1));
        _stored = (await storage.Get("log", "trial:1"))!;
    }

    [Fact] void should_keep_exactly_when_it_was_scheduled() => _stored.ScheduledAt.ShouldEqual(_scheduled.ScheduledAt);
    [Fact] void should_keep_the_payload_as_it_was_given() => _stored.Payload.ShouldEqual(_scheduled.Payload);
}
