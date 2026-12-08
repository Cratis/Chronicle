// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.Patches;
using Cratis.Monads;
using Catch = Cratis.Specifications.Catch;

namespace Cratis.Chronicle.Core.Specs.Patches.for_RebuildConstraintIndexesForDecryptedValues.when_applying_up;

public class and_starting_the_job_fails : given.a_rebuild_constraint_indexes_for_decrypted_values_patch
{
    Exception? _error;

    void Establish()
    {
        _constraintsStorage.GetDefinitions().Returns(Task.FromResult<IEnumerable<IConstraintDefinition>>(
            [new UniqueConstraintDefinition("SomeUniqueConstraint", [new("SomeEvent", ["SomeProperty"])])]));

        _jobsManager
            .Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Any<ReindexConstraintsRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Failed(StartJobError.InvalidStepPlan)));
    }

    async Task Because() => _error = await Catch.Exception(_patch.Up);

    [Fact] void should_fail_with_the_reindex_not_admitted() => _error.ShouldBeOfExactType<ConstraintReindexNotAdmitted>();
}
