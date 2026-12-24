// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

public class and_the_wildcard_request_belongs_to_another_observer : given.a_wildcard_observer_with_an_earlier_failure
{
    void Establish() => GivenReplayRequest(new ReplayObserverRequest(_observerKey with { ObserverId = "another-observer" }, ObserverType.Projection, []) { ReaderScope = ObserverReaderScope.Wildcard });

    Task Because() => CompleteReplay();

    [Fact] void should_retain_the_earlier_failure() => _failedPartitionsStorage.State.Partitions.Single().EffectiveRetryStart.ShouldEqual(new EventSequenceNumber(8));
}
