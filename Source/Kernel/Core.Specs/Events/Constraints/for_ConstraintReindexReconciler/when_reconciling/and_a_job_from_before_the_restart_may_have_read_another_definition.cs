// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events.Constraints;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexReconciler.when_reconciling;

/// <summary>
/// The job was requested for the definition that is stored again, but can have read the one stored in between. Only the
/// admission knew, and it forgets when the kernel restarts.
/// </summary>
public class and_a_job_from_before_the_restart_may_have_read_another_definition : given.an_event_store_that_can_owe_rebuilds
{
    readonly UniqueConstraintDefinition _original = Unique("UniqueEmail", "UserRegistered", "EmailChanged");
    int _startedWhileItRan;
    int _owedWhileItRan;

    async Task Establish()
    {
        await _definitions.SaveDefinition(_original);
        HoldWithJob(JobStatus.Running, _original);
        await StartKernel(stopsBeforeRebuilding: true);
        _ = _constraints.Register([Unique("UniqueEmail", "UserRegistered", "UserInvited")]);
        await StartKernel(stopsBeforeRebuilding: true);
        _ = _constraints.Register([_original]);
        await StartKernel();
        await _reconciler.Reconcile();
        _startedWhileItRan = _started.Count;
        _owedWhileItRan = (await Owed()).Count;
        EndJobs();
    }

    async Task Because()
    {
        await _reconciler.Reconcile();
        EndJobs();
        await _reconciler.Reconcile();
    }

    [Fact] void should_not_start_a_second_job_while_it_runs() => _startedWhileItRan.ShouldEqual(0);
    [Fact] void should_owe_the_rebuild_while_it_runs() => _owedWhileItRan.ShouldEqual(1);
    [Fact] void should_start_one_job_once_it_has_ended() => _started.Count.ShouldEqual(1);
    [Fact] async Task should_owe_nothing() => (await Owed()).ShouldBeEmpty();
}
