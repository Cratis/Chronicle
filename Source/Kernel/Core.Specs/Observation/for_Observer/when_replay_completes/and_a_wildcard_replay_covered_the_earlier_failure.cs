// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

public class and_a_wildcard_replay_covered_the_earlier_failure : given.a_wildcard_observer_with_an_earlier_failure
{
    void Establish() => GivenReplayRequest(new ReplayObserverRequest(_observerKey, ObserverType.Projection, []) { ReaderScope = ObserverReaderScope.Wildcard });

    Task Because() => CompleteReplay();

    [Fact] void should_clear_the_failure_after_replaying_the_partition() => _failedPartitionsStorage.State.Partitions.ShouldBeEmpty();
}
