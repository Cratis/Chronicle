// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Events.Constraints;
using Catch = Cratis.Specifications.Catch;

namespace Cratis.Chronicle.Core.Specs.Patches.for_RebuildConstraintIndexes.when_applying_up;

public class and_an_equivalent_reindex_is_outstanding : given.a_rebuild_constraint_indexes_patch
{
    Exception? _error;

    void Establish()
    {
        _constraintsStorage.GetDefinitions().Returns(Task.FromResult<IEnumerable<IConstraintDefinition>>(
            [new UniqueConstraintDefinition("SomeUniqueConstraint", [new("SomeEvent", ["SomeProperty"])])]));

        _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(ImmutableList.Create(new JobState
        {
            Id = JobId.New(),
            Status = JobStatus.Running,
            Request = new ReindexConstraintsRequest(EventSequenceId.Log, [new("SomeUniqueConstraint", true, [ConstraintChangeType.IndexedPropertiesChanged])])
        }));
    }

    async Task Because() => _error = await Catch.Exception(_patch.Up);

    [Fact] void should_not_start_another_job() =>
        _jobsManager.DidNotReceive().Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Any<ReindexConstraintsRequest>());

    [Fact] void should_complete_the_patch() => _error.ShouldBeNull();
}
