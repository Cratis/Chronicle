// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Chronicle.EventSequences;
using context = Cratis.Chronicle.Kernel.Integration.EventSequences.for_EventSequence.when_appending_with_schedules.and_it_is_already_due.context;

namespace Cratis.Chronicle.Kernel.Integration.EventSequences.for_EventSequence.when_appending_with_schedules;

[Collection(ChronicleCollection.Name)]
public class and_it_is_already_due(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : given.a_log_with_scheduled_appends(fixture)
    {
        public bool Succeeded;
        public TimeSpan AppendTook;
        public int Delivered;
        public ScheduledAppend Schedule;

        async Task Because()
        {
            var watch = Stopwatch.StartNew();
            var result = await EventStore.EventLog.AppendManyWithSchedules(
                [new EventForEventSourceId(_customer, new given.CustomerNamed("granted"))],
                [new ScheduledEvent(_key, DateTimeOffset.UtcNow.AddSeconds(-1), new EventForEventSourceId(_customer, new given.CustomerNamed("expired")))]);
            AppendTook = watch.Elapsed;
            Succeeded = result.IsSuccess;
            Delivered = await WaitForEvents(2, TimeSpan.FromSeconds(60));
            Schedule = (await ReadinessWait.Until(
                () => EventStore.EventLog.GetScheduledAppend(_key),
                schedule => schedule?.State == ScheduledAppendState.Delivered,
                TimeSpan.FromSeconds(30)))!;
        }
    }

    [Fact] void should_be_successful() => Context.Succeeded.ShouldBeTrue();
    [Fact] void should_return_without_waiting_for_the_delivery_to_time_out() => Context.AppendTook.ShouldBeLessThan(TimeSpan.FromSeconds(10));
    [Fact] void should_append_the_scheduled_event() => Context.Delivered.ShouldEqual(2);
    [Fact] void should_record_the_schedule_as_delivered() => Context.Schedule.State.ShouldEqual(ScheduledAppendState.Delivered);
}
