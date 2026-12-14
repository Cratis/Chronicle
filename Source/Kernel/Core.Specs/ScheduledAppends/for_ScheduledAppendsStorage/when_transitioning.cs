// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.ScheduledAppends.for_ScheduledAppendsStorage;

public class when_transitioning : Specification
{
    static readonly DateTimeOffset _now = DateTimeOffset.UnixEpoch.AddDays(100);
    static ScheduledAppend Schedule(string fingerprint = "a", DateTimeOffset? due = default) => new("log", "key", 0, "source", "type+1", due ?? _now, "{}", fingerprint, ScheduledAppendState.Pending, _now);

    [Fact]
    async Task should_not_let_a_cancel_win_after_the_claim()
    {
        var storage = new Storage.InMemory.ScheduledAppends.ScheduledAppendsStorage();
        await storage.Schedule(Schedule());
        (await storage.TryClaim((await storage.Get("log", "key"))!, _now, _now.AddMinutes(1))).ShouldBeTrue();
        (await storage.Cancel("log", "key", _now)).Outcome.ShouldEqual(CancelOutcome.NotPending);
    }

    [Fact]
    async Task should_not_let_a_delivery_win_after_the_cancel()
    {
        var storage = new Storage.InMemory.ScheduledAppends.ScheduledAppendsStorage();
        await storage.Schedule(Schedule());
        var read = (await storage.Get("log", "key"))!;
        await storage.Cancel("log", "key", _now);
        (await storage.TryClaim(read, _now, _now.AddMinutes(1))).ShouldBeFalse();
    }

    [Fact]
    async Task should_not_deliver_a_replaced_revision()
    {
        var storage = new Storage.InMemory.ScheduledAppends.ScheduledAppendsStorage();
        await storage.Schedule(Schedule("a"));
        var read = (await storage.Get("log", "key"))!;
        await storage.Schedule(Schedule("b"));
        (await storage.TryClaim(read, _now, _now.AddMinutes(1))).ShouldBeFalse();
    }

    [Fact]
    async Task should_not_replace_a_schedule_being_delivered()
    {
        var storage = new Storage.InMemory.ScheduledAppends.ScheduledAppendsStorage();
        await storage.Schedule(Schedule("a"));
        await storage.TryClaim((await storage.Get("log", "key"))!, _now, _now.AddMinutes(1));
        (await storage.Schedule(Schedule("b"))).Outcome.ShouldEqual(ScheduleOutcome.Delivering);
    }

    [Fact]
    async Task should_take_a_claim_again_when_its_lease_has_expired()
    {
        var storage = new Storage.InMemory.ScheduledAppends.ScheduledAppendsStorage();
        await storage.Schedule(Schedule());
        await storage.TryClaim((await storage.Get("log", "key"))!, _now, _now.AddMinutes(1));
        (await storage.GetDue(_now.AddSeconds(30), 10)).ShouldBeEmpty();
        (await storage.GetDue(_now.AddMinutes(2), 10)).Count().ShouldEqual(1);
    }

    [Fact]
    async Task should_start_a_new_revision_for_a_key_that_was_cancelled()
    {
        var storage = new Storage.InMemory.ScheduledAppends.ScheduledAppendsStorage();
        await storage.Schedule(Schedule());
        await storage.Cancel("log", "key", _now);
        var result = await storage.Schedule(Schedule());
        result.Outcome.ShouldEqual(ScheduleOutcome.Scheduled);
        result.Revision.ShouldEqual(2);
    }

    [Fact]
    async Task should_report_the_next_due_instant()
    {
        var storage = new Storage.InMemory.ScheduledAppends.ScheduledAppendsStorage();
        await storage.Schedule(Schedule(due: _now.AddDays(3)));
        (await storage.GetNextDue()).ShouldEqual(_now.AddDays(3));
    }

    [Fact]
    async Task should_purge_only_what_ended_before_the_instant()
    {
        var storage = new Storage.InMemory.ScheduledAppends.ScheduledAppendsStorage();
        await storage.Schedule(Schedule());
        await storage.Cancel("log", "key", _now);
        (await storage.Purge(_now)).ShouldEqual(0);
        (await storage.Purge(_now.AddSeconds(1))).ShouldEqual(1);
    }
}
