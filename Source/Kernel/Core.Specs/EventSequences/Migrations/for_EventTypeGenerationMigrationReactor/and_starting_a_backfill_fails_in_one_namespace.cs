// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Monads;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationMigrationReactor;

public class and_starting_a_backfill_fails_in_one_namespace : given.a_reactor
{
    Exception _error;

    void Establish()
    {
        _namespaces = [EventStoreNamespaceName.Default, OtherNamespace];
        _jobsManager.Start<IBackfillEventTypeGenerations, BackfillEventTypeGenerationsRequest>(Arg.Any<BackfillEventTypeGenerationsRequest>())
            .Returns(Result<JobId, StartJobError>.Failed(StartJobError.CouldNotPrepareJobSteps));
    }

    async Task Because() => _error = await Cratis.Specifications.Catch.Exception(() => _reactor.EventTypeGenerationAdded(_event, _context));

    [Fact] async Task should_still_start_in_the_other_namespace() =>
        await _jobs[OtherNamespace].Manager.Received(1).Start<IBackfillEventTypeGenerations, BackfillEventTypeGenerationsRequest>(new BackfillEventTypeGenerationsRequest(_event.EventTypeId));

    [Fact] void should_not_fail() => _error.ShouldBeNull();
}
