// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationMigrationReactor;

public class and_the_outstanding_job_lookup_fails_in_one_namespace : given.a_reactor
{
    Exception _error;

    void Establish()
    {
        _namespaces = [EventStoreNamespaceName.Default, OtherNamespace];
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(Task.FromResult(Cratis.Monads.Catch<IImmutableList<JobState>>.Failed(new InvalidOperationException())));
    }

    async Task Because() => _error = await Catch.Exception(() => _reactor.EventTypeGenerationAdded(_event, _context));

    [Fact] async Task should_start_in_the_other_namespace() =>
        await _jobs[OtherNamespace].Manager.Received(1).Start<IBackfillEventTypeGenerations, BackfillEventTypeGenerationsRequest>(new BackfillEventTypeGenerationsRequest(_event.EventTypeId));

    [Fact] void should_fail_with_outstanding_generation_backfills_could_not_be_read() => _error.ShouldBeOfExactType<OutstandingGenerationBackfillsCouldNotBeRead>();
}
