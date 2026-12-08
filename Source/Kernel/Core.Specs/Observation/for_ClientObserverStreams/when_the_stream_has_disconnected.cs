// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_ClientObserverStreams;

public class when_the_stream_has_disconnected : given.a_client_observer_streams
{
    bool _live;

    void Establish()
    {
        _reactorMediator.Subscribe(observer.ObserverId, connection, observer.EventStore, observer.Namespace, _reactorTarget);
        _reactorMediator.SubscribeReplayNotifications(observer.ObserverId, connection, observer.EventStore, observer.Namespace, _reactorReplayTarget);
    }

    void Because()
    {
        _reactorMediator.Disconnected(observer.ObserverId, connection, observer.EventStore, observer.Namespace, _reactorTarget, _reactorReplayTarget);
        _live = _streams.IsLive(observer, ObserverType.Reactor, connection);
    }

    [Fact] void should_not_be_live() => _live.ShouldBeFalse();
}
