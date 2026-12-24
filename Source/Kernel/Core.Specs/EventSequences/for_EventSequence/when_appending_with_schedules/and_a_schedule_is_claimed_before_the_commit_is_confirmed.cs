// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.ScheduledAppends;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_schedules;

public class and_a_schedule_is_claimed_before_the_commit_is_confirmed : given.an_append_with_schedules_whose_acknowledgment_is_lost
{
    void Establish() => _sinceTheCommit = () => Claim(FirstKey);

    async Task Because() => _result = await AppendAndLoseTheAcknowledgment(CorrelationId.New(), Schedule(FirstKey));

    [Fact] void should_be_successful() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_report_what_the_append_did() => _result.Schedules.Single().Status.ShouldEqual(ScheduleAppendStatus.Scheduled);
    [Fact] void should_report_the_revision() => _result.Schedules.Single().Revision.ShouldEqual(1);
}
