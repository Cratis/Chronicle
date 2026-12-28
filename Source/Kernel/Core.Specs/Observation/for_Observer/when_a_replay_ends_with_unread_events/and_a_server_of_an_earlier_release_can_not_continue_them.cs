// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_replay_ends_with_unread_events;

public class and_a_server_of_an_earlier_release_can_not_continue_them : given.an_observer_with_an_unfinished_replay
{
    void Establish()
    {
        _clusterReleases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ContinuedReplays, 1), (ClusterReleaseBoundary.WholeReplayEnd, 1)], 0, 0));
        _writes.Clear();
    }

    Task Because() => EndReplayAndContinue();

    [Fact] void should_not_move_past_the_unread_events() => _writes.Exists(_ => _.Next == _afterReplay).ShouldBeFalse();
    [Fact] void should_not_continue_any_partition() => _continued.ShouldBeEmpty();
    [Fact] async Task should_stay_in_replay() => (await _observer.GetState()).RunningState.ShouldEqual(ObserverRunningState.Replaying);
}
