// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_the_read_model_is_changed;

public class and_a_server_of_an_earlier_release_did_not_announce_it : given.a_subscriber_that_has_handled_an_event
{
    AppendedEvent _followingEvent;
    ObserverSubscriberResult _first;
    ObserverSubscriberResult _second;

    void Establish()
    {
        // This server still holds the announcement of the former definition.
        Announce(_readModel);
        _followingEvent = _nextEvent with { Context = _nextEvent.Context with { SequenceNumber = 44 } };
        _readModelGrain.GetDefinition().Returns(_changed);
    }

    async Task Because()
    {
        await _subscriber.OnProjectionDefinitionsChanged(_definition);
        _factory.ClearReceivedCalls();
        _first = await Deliver(_nextEvent);
        _second = await Deliver(_followingEvent);
    }

    [Fact] void should_handle_every_event() => (_first.State, _second.State).ShouldEqual((ObserverSubscriberState.Ok, ObserverSubscriberState.Ok));
    [Fact] void should_use_the_changed_read_model() => _ = _changedPipeline.Received(2).Handle(Arg.Any<AppendedEvent>());
    [Fact] void should_not_use_the_former_read_model() => _ = _cachedPipeline.DidNotReceive().Handle(Arg.Any<AppendedEvent>());
    [Fact] void should_not_build_the_pipeline_again_for_every_event() => _ = _factory.DidNotReceive().Create(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ReadModelDefinition>());
}
