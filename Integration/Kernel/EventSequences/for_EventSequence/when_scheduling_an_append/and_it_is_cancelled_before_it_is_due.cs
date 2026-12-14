// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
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
            var due = DateTimeOffset.UtcNow.AddSeconds(5);
            await EventStore.EventLog.ScheduleAppend(_key, due, _customer, new given.CustomerNamed("Alice"));
            Cancel = await EventStore.EventLog.CancelScheduledAppend(_key);

            // A sentinel due at the same time is delivered by the same pass, so once it has arrived the cancelled schedule had its turn.
            var sentinel = $"customer-{Guid.NewGuid():N}";
            await EventStore.EventLog.ScheduleAppend($"{_key}:sentinel", due, sentinel, new given.CustomerNamed("Sentinel"));
            await ReadinessWait.Until(
                async () => (await EventStore.EventLog.GetFromSequenceNumber(EventSequenceNumber.First, sentinel)).Count,
                count => count == 1,
                TimeSpan.FromSeconds(60));
            AfterTheDueTime = await CountEvents();
            Schedule = (await EventStore.EventLog.GetScheduledAppend(_key))!;
        }
    }

    [Fact] void should_cancel_it() => Context.Cancel.IsCancelled.ShouldBeTrue();
    [Fact] void should_never_append_the_event() => Context.AfterTheDueTime.ShouldEqual(0);
    [Fact] void should_record_it_as_cancelled() => Context.Schedule.State.ShouldEqual(ScheduledAppendState.Cancelled);
}
