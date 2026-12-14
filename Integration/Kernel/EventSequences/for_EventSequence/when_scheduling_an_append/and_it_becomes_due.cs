// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;
using context = Cratis.Chronicle.Kernel.Integration.EventSequences.for_EventSequence.when_scheduling_an_append.and_it_becomes_due.context;

namespace Cratis.Chronicle.Kernel.Integration.EventSequences.for_EventSequence.when_scheduling_an_append;

[Collection(ChronicleCollection.Name)]
public class and_it_becomes_due(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : given.a_log_with_scheduled_appends(fixture)
    {
        public ScheduleAppendResult Result;
        public int BeforeDue;
        public int AfterDue;
        public ScheduledAppend Schedule;

        async Task Because()
        {
            Result = await EventStore.EventLog.ScheduleAppend(_key, DateTimeOffset.UtcNow.AddSeconds(4), _customer, new given.CustomerNamed("Alice"));
            BeforeDue = await CountEvents();
            AfterDue = await WaitForEvents(1, TimeSpan.FromSeconds(60));
            Schedule = (await EventStore.EventLog.GetScheduledAppend(_key))!;
        }
    }

    [Fact] void should_schedule_it() => Context.Result.IsScheduled.ShouldBeTrue();
    [Fact] void should_append_nothing_before_it_is_due() => Context.BeforeDue.ShouldEqual(0);
    [Fact] void should_append_the_event_when_it_is_due() => Context.AfterDue.ShouldEqual(1);
    [Fact] void should_record_it_as_delivered() => Context.Schedule.State.ShouldEqual(ScheduledAppendState.Delivered);
    [Fact] void should_record_the_sequence_number() => Context.Schedule.SequenceNumber.ShouldNotBeNull();
}
