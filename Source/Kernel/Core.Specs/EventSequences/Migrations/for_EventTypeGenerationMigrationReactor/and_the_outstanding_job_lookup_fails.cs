// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Storage.Jobs;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationMigrationReactor;

public class and_the_outstanding_job_lookup_fails : given.a_reactor
{
    Exception _error;

    void Establish() => _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(Task.FromResult(Cratis.Monads.Catch<IImmutableList<JobState>>.Failed(new InvalidOperationException("The job storage is unavailable"))));

    async Task Because() => _error = await Catch.Exception(() => _reactor.EventTypeGenerationAdded(_event, _context));

    [Fact] void should_fail_the_reactor() => _error.ShouldBeOfExactType<OutstandingGenerationBackfillsCouldNotBeRead>();
    [Fact] async Task should_not_start_a_backfill() =>
        await _jobsManager.DidNotReceiveWithAnyArgs().Start<IBackfillEventTypeGenerations, BackfillEventTypeGenerationsRequest>(default!);
}
