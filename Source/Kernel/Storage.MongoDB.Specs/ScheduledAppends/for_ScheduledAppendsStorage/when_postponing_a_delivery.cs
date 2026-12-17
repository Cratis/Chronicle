// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.Storage.MongoDB.ScheduledAppends.for_ScheduledAppendsStorage;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_postponing_a_delivery(ReplicaSetMongoDBFixture fixture) : given.a_scheduled_appends_storage(fixture)
{
    ScheduledAppend _postponed;
    bool _postponedStaleRevision;
    bool _postponedUnclaimedSchedule;
    bool _claimedWhenDue;

    async Task Because()
    {
        var storage = NewStorage();
        var next = _now.AddSeconds(10);
        await storage.Schedule(Schedule());
        await storage.TryClaim((await storage.Get("log", "trial:1"))!, _now, _now.AddMinutes(1));
        await storage.RecordRefusal("log", "trial:1", 1, "previous refusal", _now, _now);
        await storage.TryClaim((await storage.Get("log", "trial:1"))!, _now, _now.AddMinutes(1));
        _postponedStaleRevision = await storage.Postpone("log", "trial:1", 2, "stale", next, _now);
        await storage.Postpone("log", "trial:1", 1, "merge in progress", next, _now);
        _postponedUnclaimedSchedule = await storage.Postpone("log", "trial:1", 1, "not claimed", next, _now);
        _postponed = (await storage.Get("log", "trial:1"))!;
        _claimedWhenDue = await storage.TryClaim(_postponed, next, next.AddMinutes(1));
    }

    [Fact] void should_only_postpone_the_claimed_revision()
    {
        _postponedStaleRevision.ShouldBeFalse();
        _postponedUnclaimedSchedule.ShouldBeFalse();
    }

    [Fact] void should_make_the_schedule_available_again_without_spending_an_attempt()
    {
        _postponed.State.ShouldEqual(ScheduledAppendState.Pending);
        _postponed.Attempts.ShouldEqual(1);
        _postponed.LastError.ShouldEqual("merge in progress");
        _postponed.LeaseExpiry.ShouldBeNull();
        _postponed.EndedAt.ShouldBeNull();
        _postponed.NextAttempt.ShouldEqual(_now.AddSeconds(10));
        _claimedWhenDue.ShouldBeTrue();
    }
}
