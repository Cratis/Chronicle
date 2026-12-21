// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Arc.Testing.Commands;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.EventSequences.Migrations;
using Cratis.Monads;

namespace Cratis.Chronicle.EventTypes.for_RerunEventTypeGenerationBackfill;

public class when_the_outstanding_job_lookup_fails : given.a_rerun_command
{
    void Establish() => _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(Task.FromResult(Catch<IImmutableList<JobState>>.Failed(new InvalidOperationException("The job storage is unavailable"))));

    async Task Because() => _result = await _scenario.Validate(new("store", "ns", _typeId));

    [Fact] void should_have_validation_errors() => _result.ShouldHaveValidationErrors();
    [Fact] async Task should_not_start_a_job() => await _jobs.DidNotReceiveWithAnyArgs().Start<IBackfillEventTypeGenerations, BackfillEventTypeGenerationsRequest>(default!);
}
