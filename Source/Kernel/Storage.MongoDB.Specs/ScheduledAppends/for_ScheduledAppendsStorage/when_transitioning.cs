// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.Storage.MongoDB.ScheduledAppends.for_ScheduledAppendsStorage;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_transitioning(ReplicaSetMongoDBFixture fixture) : given.a_scheduled_appends_storage(fixture)
{
    ScheduleResult _first;
    ScheduleResult _same;
    ScheduleResult _replaced;
    ScheduledAppend _stored;
    ScheduledAppend _claimedRead;
    bool _claimOfReplaced;
    CancelResult _cancelAfterClaim;
    bool _delivered;
    ScheduledAppend _afterDelivery;
    CancelResult _cancelAfterDelivery;
    ScheduleResult _afterCancel;

    async Task Because()
    {
        var storage = NewStorage();
        _first = await storage.Schedule(Schedule(fingerprint: "a"));
        _same = await storage.Schedule(Schedule(fingerprint: "a"));
        var readAtRevisionOne = (await storage.Get("log", "trial:1"))!;
        _replaced = await storage.Schedule(Schedule(fingerprint: "b", due: _now.AddDays(2)));
        _claimOfReplaced = await storage.TryClaim(readAtRevisionOne, _now.AddDays(3), _now.AddDays(3).AddMinutes(1));
        _stored = (await storage.Get("log", "trial:1"))!;

        _claimedRead = _stored;
        await storage.TryClaim(_stored, _now.AddDays(3), _now.AddDays(3).AddMinutes(1));
        _cancelAfterClaim = await storage.Cancel("log", "trial:1", _now.AddDays(3));
        _delivered = await storage.MarkDelivered("log", "trial:1", 2, 42, _now.AddDays(3));
        _afterDelivery = (await storage.Get("log", "trial:1"))!;
        _cancelAfterDelivery = await storage.Cancel("log", "trial:1", _now.AddDays(4));
        _afterCancel = await storage.Schedule(Schedule(fingerprint: "c"));
    }

    [Fact] void should_store_the_first_revision() => _first.ShouldEqual(new ScheduleResult(ScheduleOutcome.Scheduled, 1));
    [Fact] void should_leave_the_same_content_alone() => _same.ShouldEqual(new ScheduleResult(ScheduleOutcome.AlreadyScheduled, 1));
    [Fact] void should_replace_a_pending_schedule_with_the_next_revision() => _replaced.ShouldEqual(new ScheduleResult(ScheduleOutcome.Scheduled, 2));
    [Fact] void should_keep_the_replacing_due_time() => _stored.Due.ShouldEqual(_now.AddDays(2));
    [Fact] void should_not_deliver_a_replaced_revision() => _claimOfReplaced.ShouldBeFalse();
    [Fact] void should_not_cancel_what_is_being_delivered() => _cancelAfterClaim.Outcome.ShouldEqual(CancelOutcome.NotPending);
    [Fact] void should_record_the_delivery() => _delivered.ShouldBeTrue();
    [Fact] void should_keep_the_sequence_number() => _afterDelivery.SequenceNumber.ShouldEqual(42UL);
    [Fact] void should_end_as_delivered() => _afterDelivery.State.ShouldEqual(ScheduledAppendState.Delivered);
    [Fact] void should_not_cancel_what_was_delivered() => _cancelAfterDelivery.State.ShouldEqual(ScheduledAppendState.Delivered);
    [Fact] void should_start_a_new_revision_after_it_ended() => _afterCancel.ShouldEqual(new ScheduleResult(ScheduleOutcome.Scheduled, 3));
}
