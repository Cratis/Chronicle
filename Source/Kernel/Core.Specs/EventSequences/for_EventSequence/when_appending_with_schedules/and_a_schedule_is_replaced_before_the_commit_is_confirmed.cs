// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.ScheduledAppends;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_schedules;

public class and_a_schedule_is_replaced_before_the_commit_is_confirmed : given.an_append_with_schedules_whose_acknowledgment_is_lost
{
    void Establish() => _sinceTheCommit = () => Replace(FirstKey);

    async Task Because() => _result = await AppendAndLoseTheAcknowledgment(CorrelationId.New(), Schedule(FirstKey), Schedule(SecondKey));

    [Fact] void should_be_successful() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_only_leave_the_replaced_schedule_unknown() => _result.Schedules.Select(schedule => schedule.Status).ToArray()
        .ShouldEqual([ScheduleAppendStatus.OutcomeUnknown, ScheduleAppendStatus.Scheduled]);
}
