// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.ScheduledAppends;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_schedules;

public class and_the_commit_is_confirmed_by_reading_it_back : given.an_append_with_schedules_whose_acknowledgment_is_lost
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_report_each_schedule_in_the_order_given(bool reportNumbersAsTaken)
    {
        await Append(CorrelationId.New(), Schedule(SecondKey) with { Due = _due.AddDays(1) });
        _reportNumbersAsTaken = reportNumbersAsTaken;

        _result = await AppendAndLoseTheAcknowledgment(CorrelationId.New(), Schedule(SecondKey), Schedule(FirstKey));

        _result.IsSuccess.ShouldBeTrue();
        _durableStorage.Events.Count.ShouldEqual(2);
        _result.Schedules.Select(schedule => (schedule.Status, schedule.Revision)).ToArray()
            .ShouldEqual([(ScheduleAppendStatus.Scheduled, 2L), (ScheduleAppendStatus.Scheduled, 1L)]);
    }
}
