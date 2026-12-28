// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_the_read_model_is_changed;

[PerFactSpecificationLifecycle]
public class and_an_ownerless_replay_delivers : given.a_subscriber_that_has_handled_an_event
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task should_keep_the_held_pipeline_for_replay_and_adopt_the_announcement_for_live_delivery(bool asPage, bool invalidated)
    {
        Change();
        _bindingWasInvalidated = invalidated;
        var context = asPage
            ? new ObserverSubscriberContext(null) { ReplayEpoch = new(Guid.NewGuid()) }
            : new ObserverSubscriberContext(null) { Origin = ObservationOrigin.Replay };
        var replay = asPage
            ? await _subscriber.OnNextPage([_nextEvent], context)
            : await _subscriber.OnNext("the-partition", [_nextEvent], context);
        var liveEvent = _nextEvent with { Context = _nextEvent.Context with { SequenceNumber = 44 } };
        var live = await Deliver(liveEvent);

        (replay.State, live.State).ShouldEqual((ObserverSubscriberState.Ok, ObserverSubscriberState.Ok));
        await _cachedPipeline.Received(1).Handle(_nextEvent);
        await _changedPipeline.DidNotReceive().Handle(_nextEvent);
        await _changedPipeline.Received(1).Handle(liveEvent);
    }
}
