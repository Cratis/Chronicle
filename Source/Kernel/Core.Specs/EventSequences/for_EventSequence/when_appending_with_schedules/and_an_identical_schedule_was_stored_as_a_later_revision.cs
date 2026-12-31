// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.ScheduledAppends;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_schedules;

/// <summary>
/// A later revision can have been pending already, or have been scheduled again after the one of this append ended.
/// </summary>
public class and_an_identical_schedule_was_stored_as_a_later_revision : given.an_append_with_schedules_whose_acknowledgment_is_lost
{
    async Task Establish()
    {
        await Append(CorrelationId.New(), Schedule(FirstKey) with { Due = _due.AddDays(1) });
        await Append(CorrelationId.New(), Schedule(FirstKey));
    }

    async Task Because() => _result = await AppendAndLoseTheAcknowledgment(CorrelationId.New(), Schedule(FirstKey));

    [Fact] void should_be_successful() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_say_the_outcome_is_unknown() => _result.Schedules.Single().Status.ShouldEqual(ScheduleAppendStatus.OutcomeUnknown);
}
