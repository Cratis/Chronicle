// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexReconciler.when_reconciling;

/// <summary>
/// A job that stops while preparing can be removed as dead, so it is no guarantee that the index is rebuilt.
/// </summary>
public class and_a_reused_job_is_still_preparing : given.an_event_store_that_can_owe_rebuilds
{
    int _owedWhilePreparing;

    async Task Establish()
    {
        HoldWithJob(JobStatus.PreparingJob, Unique("UniqueEmail", "UserRegistered"));
        await _constraints.Register([Unique("UniqueEmail", "UserRegistered")]);
        _owedWhilePreparing = (await Owed()).Count;
        EndJobs();
    }

    async Task Because() => await _reconciler.Reconcile();

    [Fact] void should_owe_the_rebuild_while_the_job_prepares() => _owedWhilePreparing.ShouldEqual(1);
    [Fact] void should_start_a_new_job() => StartedNames.ShouldContainOnly("UniqueEmail");
    [Fact] async Task should_owe_nothing() => (await Owed()).ShouldBeEmpty();
}
