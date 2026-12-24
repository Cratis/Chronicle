// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Monads;

namespace Cratis.Chronicle.Core.Specs.Patches.for_RebuildConstraintIndexes.when_applying_up;

public class and_an_outstanding_reindex_does_not_cover_every_constraint : given.a_rebuild_constraint_indexes_patch
{
    void Establish()
    {
        _constraintsStorage.GetDefinitions().Returns(Task.FromResult<IEnumerable<IConstraintDefinition>>(
            [
                new UniqueConstraintDefinition("SomeUniqueConstraint", [new("SomeEvent", ["SomeProperty"])]),
                new UniqueConstraintDefinition("CoveredConstraint", [new("SomeEvent", ["OtherProperty"])])
            ]));

        _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(ImmutableList.Create(
            new JobState
            {
                Id = JobId.New(),
                Status = JobStatus.Running,
                Request = new ReindexConstraintsRequest(EventSequenceId.Log, [new("CoveredConstraint", true, [ConstraintChangeType.IndexedPropertiesChanged])])
            },
            new JobState
            {
                Id = JobId.New(),
                Status = JobStatus.Running,
                Request = new ReindexConstraintsRequest("other-sequence", [new("SomeUniqueConstraint", true, [ConstraintChangeType.IndexedPropertiesChanged])])
            }));

        _jobsManager.Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Any<ReindexConstraintsRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
    }

    async Task Because() => await _patch.Up();

    [Fact] void should_start_a_reindex_of_only_the_uncovered_constraint() =>
        _jobsManager.Received(1).Start<IReindexConstraints, ReindexConstraintsRequest>(
            Arg.Is<ReindexConstraintsRequest>(_ => _.Changes.Single().Name == "SomeUniqueConstraint"));
}
