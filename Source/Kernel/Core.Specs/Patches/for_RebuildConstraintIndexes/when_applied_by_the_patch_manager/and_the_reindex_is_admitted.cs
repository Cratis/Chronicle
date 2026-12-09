// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Patching;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.Patches;
using Cratis.Monads;

namespace Cratis.Chronicle.Core.Specs.Patches.for_RebuildConstraintIndexes.when_applied_by_the_patch_manager;

public class and_the_reindex_is_admitted : given.a_patch_manager_with_the_patch
{
    void Establish() => _jobsManager.Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Any<ReindexConstraintsRequest>())
        .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));

    async Task Because() => await _manager.ApplyPatchesFor(_version);

    [Fact] async Task should_record_the_patch_once() =>
        await _patchStorage.Received(1).Save(Arg.Is<AppliedPatch>(_ => _.Name == nameof(RebuildConstraintIndexes)));

    [Fact] async Task should_start_one_reindex_job_for_the_namespace() =>
        await _jobsManager.Received(1).Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Any<ReindexConstraintsRequest>());
}
