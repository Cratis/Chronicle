// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_ownership_moves;

public class and_handled_events_are_reported_after_the_move : given.a_live_observer_with_guarded_state
{
    Exception? _callFailure;

    void Establish() => _observerHandledCountsStorage.ClearReceivedCalls();

    async Task Because()
    {
        await MoveDefinition();
        _callFailure = await Catch.Exception(() => _observer
            .ReportHandledEvents("partition", new Dictionary<EventTypeId, EventCount> { ["type"] = 2UL }, JobStepId.New(), 0UL)
            .WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System));
    }

    [Fact] void should_finish() => _callFailure.ShouldBeNull();
    [Fact] void should_not_store_handled_counts() => _observerHandledCountsStorage.ReceivedCalls().ShouldBeEmpty();
    [Fact] async Task should_be_unsubscribed() => (await _observer.IsSubscribed()).ShouldBeFalse();
}
