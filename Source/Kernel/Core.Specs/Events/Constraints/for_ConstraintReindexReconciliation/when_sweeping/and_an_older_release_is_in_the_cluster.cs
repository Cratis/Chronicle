// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexReconciliation.when_sweeping;

/// <summary>
/// A silo of an earlier release cannot activate the reconciler.
/// </summary>
public class and_an_older_release_is_in_the_cluster : given.two_event_stores
{
    async Task Establish()
    {
        await SecondStoreOwesARebuild();
        _releases.Summarize().Returns(new ClusterReleaseSummary(
            [(ClusterReleaseBoundary.ConstraintReindexObligations, 1), (new(ClusterReleaseBoundary.ConstraintReindexObligations.Major - 1, 0, 0), 1)],
            0,
            0));
    }

    async Task Because() => await _reconciliation.Sweep();

    [Fact] void should_not_activate_any_grain() => _grainFactory.ReceivedCalls().ShouldBeEmpty();
}
