// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_ownership_moves;

public class and_the_definition_moves_during_a_delivery : given.a_live_observer_with_a_delivering_subscriber
{
    ObserverState _before;
    Exception? _callFailure;

    void Establish() => _subscriber
        .OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
        .Returns(async _ =>
        {
            await MoveDefinition();
            _before = await _guarded.Get(_observerId);
            return ObserverSubscriberResult.Failed(42UL, "boom");
        });

    async Task Because() => _callFailure = await Catch.Exception(() => _observer
        .Handle("partition", [
            AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 42UL),
            AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 43UL)])
        .WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System));

    [Fact] void should_finish() => _callFailure.ShouldBeNull();
    [Fact] async Task should_keep_the_new_owners_state_unchanged() => AssertUnchangedSnapshot(_before, await _guarded.Get(_observerId));
    [Fact] async Task should_not_store_a_position_past_the_failed_event() => ((await _guarded.Get(_observerId)).NextEventSequenceNumber.Value <= 43UL).ShouldBeTrue();
}
