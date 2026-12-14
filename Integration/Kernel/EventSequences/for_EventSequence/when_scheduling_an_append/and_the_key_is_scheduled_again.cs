// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using context = Cratis.Chronicle.Kernel.Integration.EventSequences.for_EventSequence.when_scheduling_an_append.and_the_key_is_scheduled_again.context;

namespace Cratis.Chronicle.Kernel.Integration.EventSequences.for_EventSequence.when_scheduling_an_append;

[Collection(ChronicleCollection.Name)]
public class and_the_key_is_scheduled_again(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : given.a_log_with_scheduled_appends(fixture)
    {
        public ScheduleAppendResult Replaced;
        public ScheduleAppendResult Again;
        public int Count;
        public string Name;

        async Task Because()
        {
            await EventStore.EventLog.ScheduleAppend(_key, DateTimeOffset.UtcNow.AddDays(30), _customer, new given.CustomerNamed("First"));
            Replaced = await EventStore.EventLog.ScheduleAppend(_key, DateTimeOffset.UtcNow.AddSeconds(3), _customer, new given.CustomerNamed("Second"));
            Count = await WaitForEvents(1, TimeSpan.FromSeconds(60));
            await Task.Delay(TimeSpan.FromSeconds(3));
            Count = await CountEvents();
            Name = ((given.CustomerNamed)(await EventStore.EventLog.GetFromSequenceNumber(EventSequenceNumber.First, _customer))[0].Content).Name;
            Again = await EventStore.EventLog.ScheduleAppend(_key, DateTimeOffset.UtcNow.AddSeconds(3), _customer, new given.CustomerNamed("Second"));
        }
    }

    [Fact] void should_replace_it_with_the_next_revision() => Context.Replaced.Revision.ShouldEqual(2);
    [Fact] void should_append_one_event() => Context.Count.ShouldEqual(1);
    [Fact] void should_append_the_replacing_event() => Context.Name.ShouldEqual("Second");
    [Fact] void should_start_a_new_revision_once_it_was_delivered() => Context.Again.Revision.ShouldEqual(3);
}
