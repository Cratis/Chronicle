// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexReconciler.when_reconciling;

/// <summary>
/// A stopped job can hold a constraint for days, and a pass runs every few minutes.
/// </summary>
public class and_the_rebuild_stays_owed_for_the_same_reason : given.an_event_store_that_can_owe_rebuilds
{
    int _afterTwoPasses;

    int Warnings => _logger.Entries.Count(_ => _.Level == LogLevel.Warning);

    async Task Establish()
    {
        HoldWithJob(JobStatus.Stopped, Unique("UniqueEmail", "UserInvited"));
        await _constraints.Register([Unique("UniqueEmail", "UserRegistered")]);
        await _reconciler.Reconcile();
        await _reconciler.Reconcile();
        _afterTwoPasses = Warnings;
        _time.Now += TimeSpan.FromDays(1);
    }

    async Task Because() => await _reconciler.Reconcile();

    [Fact] void should_warn_once_at_first() => _afterTwoPasses.ShouldEqual(1);
    [Fact] void should_remind_after_a_day() => Warnings.ShouldEqual(2);
}
