// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.EventSequences.Migrations;
using Cratis.Monads;

namespace Cratis.Chronicle.EventTypes.for_RerunEventTypeGenerationBackfill;

public class when_starting_the_job_fails : given.a_rerun_command
{
    void Establish() => _jobs.Start<IBackfillEventTypeGenerations, BackfillEventTypeGenerationsRequest>(Arg.Any<BackfillEventTypeGenerationsRequest>()).Returns(Result<JobId, StartJobError>.Failed(StartJobError.CouldNotPrepareJobSteps));

    async Task Because() => _result = await _scenario.Execute(new("store", "ns", _typeId));

    [Fact] void should_not_claim_success() => _result.IsSuccess.ShouldBeFalse();
}
