// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.ScheduledAppends;
using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_schedules;

public class and_a_schedule_is_being_delivered : given.an_event_sequence_with_schedules
{
    async Task Establish()
    {
        await AppendWithSchedules(Schedule("trial:vessel-1"));
        var pending = await _schedules.Get(SequenceId.Value, "trial:vessel-1");
        (await _schedules.TryClaim(pending!, _due, _due.AddMinutes(1))).ShouldBeTrue();
    }

    async Task Because() => _result = await _eventSequence.AppendManyWithSchedules(
        [AnEvent],
        CorrelationId.New(),
        [],
        Concepts.Identities.Identity.System,
        new(new Dictionary<EventSourceId, Concepts.EventSequences.Concurrency.ConcurrencyScope>()),
        [Schedule("trial:vessel-1") with { Due = _due.AddDays(1) }]);

    [Fact] void should_not_be_successful() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_say_the_schedule_is_being_delivered() => _result.Errors.ShouldContain(AppendError.SchedulesDelivering);
    [Fact] void should_append_only_the_first_event() => _durableStorage.Events.Count().ShouldEqual(1);
}
