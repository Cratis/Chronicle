// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;
using context = Cratis.Chronicle.Kernel.Integration.EventSequences.for_EventSequence.when_appending_with_schedules.and_a_schedule_is_refused.context;

namespace Cratis.Chronicle.Kernel.Integration.EventSequences.for_EventSequence.when_appending_with_schedules;

[Collection(ChronicleCollection.Name)]
public class and_a_schedule_is_refused(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : given.a_log_with_scheduled_appends(fixture)
    {
        public bool Succeeded;
        public bool SaidRefused;
        public int Events;

        async Task Because()
        {
            var result = await EventStore.EventLog.AppendManyWithSchedules(
                [new EventForEventSourceId(_customer, new given.CustomerNamed("granted"))],
                [new ScheduledEvent(new string('k', 400), DateTimeOffset.UtcNow.AddDays(1), new EventForEventSourceId(_customer, new given.CustomerNamed("expired")))]);
            Succeeded = result.IsSuccess;
            SaidRefused = result.Errors.Any(error => error.Value == "SchedulesRefused");
            Events = await CountEvents();
        }
    }

    [Fact] void should_not_be_successful() => Context.Succeeded.ShouldBeFalse();
    [Fact] void should_say_a_schedule_was_refused() => Context.SaidRefused.ShouldBeTrue();
    [Fact] void should_append_nothing() => Context.Events.ShouldEqual(0);
}
