// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexReconciler.when_reconciling;

/// <summary>
/// The admission remembers what waits in memory only, so a restart forgets it.
/// </summary>
public class and_the_rebuild_only_waited_for_another_job : given.an_event_store_that_can_owe_rebuilds
{
    int _startedWhileWaiting;
    int _owedWhileWaiting;

    async Task Establish()
    {
        HoldWithJob(JobStatus.Running, Unique("UniqueEmail", "UserInvited"));
        await _constraints.Register([Unique("UniqueEmail", "UserRegistered")]);
        await _reconciler.Reconcile();
        _startedWhileWaiting = _started.Count;
        _owedWhileWaiting = (await Owed()).Count;
        EndJobs();
        await StartKernel();
    }

    async Task Because() => await _reconciler.Reconcile();

    [Fact] void should_not_start_a_second_job_while_the_other_runs() => _startedWhileWaiting.ShouldEqual(0);
    [Fact] void should_owe_the_rebuild_while_it_waits() => _owedWhileWaiting.ShouldEqual(1);
    [Fact] void should_start_the_rebuild() => StartedNames.ShouldContainOnly("UniqueEmail");
    [Fact] async Task should_owe_nothing() => (await Owed()).ShouldBeEmpty();
}
