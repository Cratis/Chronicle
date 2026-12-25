// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.Patches;
using Cratis.Monads;
using Catch = Cratis.Specifications.Catch;

namespace Cratis.Chronicle.Core.Specs.Patches.for_RebuildConstraintIndexes.when_applying_up;

public class and_starting_the_job_fails_in_one_of_two_namespaces : given.a_rebuild_constraint_indexes_patch
{
    Exception? _error;
    EventStoreNamespaceName _otherNamespace;
    IJobsManager _otherJobsManager;

    void Establish()
    {
        _otherNamespace = "other-namespace";
        _otherJobsManager = Substitute.For<IJobsManager>();
        _otherJobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(ImmutableList<JobState>.Empty);

        _namespaces.GetAll().Returns(Task.FromResult<IEnumerable<EventStoreNamespaceName>>([_namespace, _otherNamespace]));
        _grainFactory.GetGrain<IJobsManager>(0, new JobsManagerKey(_eventStore, _otherNamespace)).Returns(_otherJobsManager);
        _grainFactory.ForwardReindexAdmissionTo(_otherJobsManager, new(EventSequenceId.Log, _eventStore, _otherNamespace));

        _constraintsStorage.GetDefinitions().Returns(Task.FromResult<IEnumerable<IConstraintDefinition>>(
            [new UniqueConstraintDefinition("SomeUniqueConstraint", [new("SomeEvent", ["SomeProperty"])])]));

        _jobsManager
            .Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Any<ReindexConstraintsRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Failed(StartJobError.CouldNotPrepareJobSteps)));
        _otherJobsManager
            .Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Any<ReindexConstraintsRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
    }

    async Task Because() => _error = await Catch.Exception(_patch.Up);

    [Fact] void should_fail_with_the_reindex_not_admitted() => _error.ShouldBeOfExactType<ConstraintReindexNotAdmitted>();

    [Fact] void should_start_reindex_job_for_the_other_namespace() =>
        _otherJobsManager.Received(1).Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Any<ReindexConstraintsRequest>());
}
