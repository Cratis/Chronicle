// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.ScheduledAppends;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_schedules;

public class and_an_identical_schedule_was_pending_before_the_lost_acknowledgment : given.an_append_with_schedules_whose_acknowledgment_is_lost
{
    readonly CorrelationId _reusedCorrelation = CorrelationId.New();

    async Task Establish() => await Append(_reusedCorrelation, Schedule(FirstKey));

    async Task Because() => _result = await AppendAndLoseTheAcknowledgment(_reusedCorrelation, Schedule(FirstKey));

    [Fact] void should_be_successful() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_report_it_as_already_scheduled() => _result.Schedules.Single().Status.ShouldEqual(ScheduleAppendStatus.AlreadyScheduled);
    [Fact] void should_report_the_pending_revision() => _result.Schedules.Single().Revision.ShouldEqual(1);
}
