// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.Storage.MongoDB.ScheduledAppends.for_ScheduledAppendsStorage;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_delivery_is_refused(ReplicaSetMongoDBFixture fixture) : given.a_scheduled_appends_storage(fixture)
{
    ScheduledAppend _retry;
    ScheduledAppend _failed;
    IEnumerable<ScheduledAppend> _dueBeforeBackoff;
    IEnumerable<ScheduledAppend> _dueAfterBackoff;
    DateTimeOffset? _nextDue;
    int _purgedEarly;
    int _purgedLater;

    async Task Because()
    {
        var storage = NewStorage();
        await storage.Schedule(Schedule());
        await storage.TryClaim((await storage.Get("log", "trial:1"))!, _now, _now.AddMinutes(1));
        await storage.RecordRefusal("log", "trial:1", 1, "constraint", _now.AddSeconds(10), _now);
        _retry = (await storage.Get("log", "trial:1"))!;
        _dueBeforeBackoff = await storage.GetDue(_now.AddSeconds(5), 10);
        _dueAfterBackoff = await storage.GetDue(_now.AddSeconds(10), 10);
        _nextDue = await storage.GetNextDue();

        await storage.TryClaim(_retry, _now.AddSeconds(10), _now.AddMinutes(1));
        await storage.RecordRefusal("log", "trial:1", 1, "constraint again", null, _now.AddSeconds(10));
        _failed = (await storage.Get("log", "trial:1"))!;
        _purgedEarly = await storage.Purge(_now.AddSeconds(10));
        _purgedLater = await storage.Purge(_now.AddSeconds(11));
    }

    [Fact] void should_try_again_later() => _retry.State.ShouldEqual(ScheduledAppendState.Pending);
    [Fact] void should_count_the_attempt() => _retry.Attempts.ShouldEqual(1);
    [Fact] void should_keep_the_reason() => _retry.LastError.ShouldEqual("constraint");
    [Fact] void should_not_be_due_before_the_backoff() => _dueBeforeBackoff.ShouldBeEmpty();
    [Fact] void should_be_due_after_the_backoff() => _dueAfterBackoff.Count().ShouldEqual(1);
    [Fact] void should_report_the_next_attempt_as_next_due() => _nextDue.ShouldEqual(_now.AddSeconds(10));
    [Fact] void should_fail_when_there_is_no_next_attempt() => _failed.State.ShouldEqual(ScheduledAppendState.Failed);
    [Fact] void should_keep_the_last_error() => _failed.LastError.ShouldEqual("constraint again");
    [Fact] void should_keep_a_failed_schedule_until_the_retention_ends() => _purgedEarly.ShouldEqual(0);
    [Fact] void should_purge_it_afterwards() => _purgedLater.ShouldEqual(1);
}
