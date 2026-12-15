// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;
using context = Cratis.Chronicle.Kernel.Integration.EventSequences.for_EventSequence.when_appending_with_schedules.and_it_becomes_due.context;

namespace Cratis.Chronicle.Kernel.Integration.EventSequences.for_EventSequence.when_appending_with_schedules;

[Collection(ChronicleCollection.Name)]
public class and_it_becomes_due(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : given.a_log_with_scheduled_appends(fixture)
    {
        public bool Succeeded;
        public bool Scheduled;
        public int RightAfter;
        public int AfterDue;
        public ScheduledAppend Schedule;

        async Task Because()
        {
            var result = await EventStore.EventLog.AppendManyWithSchedules(
                [new EventForEventSourceId(_customer, new given.CustomerNamed("granted"))],
                [new ScheduledEvent(_key, DateTimeOffset.UtcNow.AddSeconds(4), new EventForEventSourceId(_customer, new given.CustomerNamed("expired")))]);
            Succeeded = result.IsSuccess;
            Scheduled = result.Schedules.Single().IsScheduled;
            RightAfter = await CountEvents();
            AfterDue = await WaitForEvents(2, TimeSpan.FromSeconds(60));
            Schedule = (await EventStore.EventLog.GetScheduledAppend(_key))!;
        }
    }

    [Fact] void should_be_successful() => Context.Succeeded.ShouldBeTrue();
    [Fact] void should_report_the_schedule_as_scheduled() => Context.Scheduled.ShouldBeTrue();
    [Fact] void should_append_the_event_straight_away() => Context.RightAfter.ShouldEqual(1);
    [Fact] void should_append_the_scheduled_event_when_it_is_due() => Context.AfterDue.ShouldEqual(2);
    [Fact] void should_record_the_schedule_as_delivered() => Context.Schedule.State.ShouldEqual(ScheduledAppendState.Delivered);
}
