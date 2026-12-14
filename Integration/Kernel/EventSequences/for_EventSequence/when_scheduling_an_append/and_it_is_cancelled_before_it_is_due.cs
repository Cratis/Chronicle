// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;
using context = Cratis.Chronicle.Kernel.Integration.EventSequences.for_EventSequence.when_scheduling_an_append.and_it_is_cancelled_before_it_is_due.context;

namespace Cratis.Chronicle.Kernel.Integration.EventSequences.for_EventSequence.when_scheduling_an_append;

[Collection(ChronicleCollection.Name)]
public class and_it_is_cancelled_before_it_is_due(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : given.a_log_with_scheduled_appends(fixture)
    {
        public CancelScheduledAppendResult Cancel;
        public int AfterTheDueTime;
        public ScheduledAppend Schedule;

        async Task Because()
        {
            await EventStore.EventLog.ScheduleAppend(_key, DateTimeOffset.UtcNow.AddSeconds(5), _customer, new given.CustomerNamed("Alice"));
            Cancel = await EventStore.EventLog.CancelScheduledAppend(_key);
            await Task.Delay(TimeSpan.FromSeconds(10));
            AfterTheDueTime = await CountEvents();
            Schedule = (await EventStore.EventLog.GetScheduledAppend(_key))!;
        }
    }

    [Fact] void should_cancel_it() => Context.Cancel.IsCancelled.ShouldBeTrue();
    [Fact] void should_never_append_the_event() => Context.AfterTheDueTime.ShouldEqual(0);
    [Fact] void should_record_it_as_cancelled() => Context.Schedule.State.ShouldEqual(ScheduledAppendState.Cancelled);
}
