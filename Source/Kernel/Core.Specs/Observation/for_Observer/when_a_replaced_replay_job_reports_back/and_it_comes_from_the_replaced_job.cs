// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_replaced_replay_job_reports_back;

public class and_it_comes_from_the_replaced_job : given.a_paused_replay_replaced_for_a_definition_change
{
    async Task Because() => await _observer.ReplayedSuccessfullySince(44UL, new Dictionary<Key, EventSequenceNumber>(), [], DateTimeOffset.UtcNow, null, _earlierJob);

    [Fact] void should_remain_in_replay() => _stateStorage.State.RunningState.ShouldEqual(ObserverRunningState.Replaying);
    [Fact] void should_keep_the_replay_pending() => _stateStorage.State.IsReplaying.ShouldBeTrue();
}
