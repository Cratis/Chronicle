// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Patching;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.Patches;
using Cratis.Monads;
using Catch = Cratis.Specifications.Catch;

namespace Cratis.Chronicle.Core.Specs.Patches.for_RebuildConstraintIndexes.when_applied_by_the_patch_manager;

public class and_the_reindex_is_not_admitted : given.a_patch_manager_with_the_patch
{
    Exception? _error;

    void Establish() => _jobsManager.Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Any<ReindexConstraintsRequest>())
        .Returns(Task.FromResult(Result<JobId, StartJobError>.Failed(StartJobError.CouldNotPrepareJobSteps)));

    async Task Because() => _error = await Catch.Exception(() => _manager.ApplyPatchesFor(_version));

    [Fact] void should_fail_with_the_reindex_not_admitted() => _error.ShouldBeOfExactType<ConstraintReindexNotAdmitted>();
    [Fact] async Task should_not_record_the_patch() => await _patchStorage.DidNotReceive().Save(Arg.Any<AppliedPatch>());
    [Fact] async Task should_not_advance_the_patched_version() => await _patchStorage.DidNotReceive().SetPatchedVersion(Arg.Any<SemanticVersion>());
}
