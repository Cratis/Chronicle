// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Patches;
using Microsoft.Extensions.Logging;

namespace Orleans.Hosting.for_ChronicleServerStartupTask.when_executing;

public class and_a_constraint_reindex_is_not_admitted : given.a_startup_task
{
    readonly ConstraintReindexNotAdmitted _refusal = new([new("store", "ns", "log", nameof(StartJobError.CouldNotPrepareJobSteps))]);
    Exception? _failure;

    void Establish() => _patchRunner.ApplyPatches(Arg.Any<CancellationToken>()).Returns(_ => Task.FromException(_refusal));

    async Task Because() => _failure = await Catch.Exception(Execute);

    [Fact] void should_complete_startup() => _failure.ShouldBeNull();

    [Fact] void should_log_that_patching_remains_pending() => LogEntries.Any(_ =>
        _.Event == nameof(ChronicleServerStartupTaskLogging.PatchingLeftPending) && _.Level == LogLevel.Error && _.Exception == _refusal).ShouldBeTrue();

    [Fact] async Task should_ask_the_runner_once() => await _patchRunner.Received(1).ApplyPatches(Arg.Any<CancellationToken>());
}
