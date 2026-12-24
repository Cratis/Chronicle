// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_schedules;

public class and_the_outcome_of_a_schedule_is_unknown : given.a_scheduled_append
{
    AppendManyResult _result;

    void Establish() => _appendResponse.Schedules = [new() { Status = Contracts.ScheduledAppends.ScheduleAppendStatus.OutcomeUnknown }];

    async Task Because() => _result = await _eventSequence.AppendManyWithSchedules(
        [new EventForEventSourceId("vessel-1", "granted")],
        [new ScheduledEvent("trial:vessel-1", DateTimeOffset.UnixEpoch, new EventForEventSourceId("vessel-1", "expired"))]);

    [Fact] void should_be_successful() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_report_the_outcome_as_unknown() => _result.Schedules.Single().Status.ShouldEqual(ScheduleAppendStatus.OutcomeUnknown);
    [Fact] void should_not_claim_it_is_scheduled() => _result.Schedules.Single().IsScheduled.ShouldBeFalse();
}
